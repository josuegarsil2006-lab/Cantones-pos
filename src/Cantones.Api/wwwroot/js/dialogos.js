// dialogos.js — Diálogos de la caja: cliente/entrega y notas de cocina.
"use strict";
import { h, poner, avisar } from "./dom.js";
import { api } from "./api.js";
import { estado, avisarCambio } from "./estado.js";
export { confirmar } from "./ui.js";

function cabecera(id, titulo, subtitulo, dialogo) {
  const cerrar = h("button", { type: "button", class: "cerrar", "aria-label": "Cerrar" }, "×");
  cerrar.addEventListener("click", () => dialogo.close());
  return h("div", { class: "dialogo-cab" },
    h("div", {}, h("h2", { id }, titulo), subtitulo ? h("p", {}, subtitulo) : null), cerrar);
}

function campo(etiqueta, id, valor, extra = {}) {
  const input = h("input", { class: "entrada", id, ...extra });
  input.value = valor ?? "";
  return h("div", { class: "campo" }, h("label", { for: id }, etiqueta), input);
}

function selectorZona(e) {
  const zonas = estado.negocio.zonas || [];
  if (!zonas.length) return null;
  const s = h("select", { class: "entrada", id: "c-zona" }, h("option", { value: "" }, "Elegí la zona…"),
    zonas.map((z) => h("option", { value: z.tarifa }, `${z.nombre} · C$ ${z.tarifa}`)));
  s.addEventListener("change", () => { if (s.value) document.getElementById("c-envio").value = s.value; });
  return h("div", { class: "campo" }, h("label", { for: "c-zona" }, "Zona"), s);
}

function camposEntrega(e) {
  const repartidores = estado.negocio.repartidores || [];
  const rep = campo("Repartidor", "c-repartidor", e?.repartidor, { maxlength: 60, list: "lista-repartidores" });
  return [
    h("div", { class: "campos-2" },
      campo("Teléfono", "c-telefono", e?.telefono, { inputmode: "tel", maxlength: 20, autocomplete: "off" }),
      campo("Costo de envío (C$)", "c-envio", e?.costoEnvio ?? estado.negocio.tarifaDelivery ?? 0, { type: "number", min: 0, step: 5, inputmode: "decimal" })),
    selectorZona(e),
    campo("Dirección", "c-direccion", e?.direccion, { maxlength: 200 }),
    h("div", { class: "campos-2" }, campo("Referencia", "c-referencia", e?.referencia, { maxlength: 200 }), rep),
    h("datalist", { id: "lista-repartidores" }, repartidores.map((r) => h("option", { value: r }))),
  ];
}

function leerCliente(d) {
  const v = (id) => d.querySelector("#" + id)?.value.trim() ?? "";
  return {
    nombreCliente: v("c-nombre"), telefono: v("c-telefono"), direccion: v("c-direccion"),
    referencia: v("c-referencia"), costoEnvio: Number(v("c-envio") || 0), repartidor: v("c-repartidor"),
  };
}

/** Busca en la base de clientes por nombre o teléfono y rellena los datos al tocar uno. */
function buscadorClientes(d) {
  const caja = h("input", { type: "search", class: "entrada", id: "c-buscar", placeholder: "Buscar cliente por nombre o teléfono…", autocomplete: "off", "aria-label": "Buscar cliente guardado" });
  const lista = h("div", { class: "clientes-hallados", role: "listbox" });
  const poner_ = (id, v) => { const e = d.querySelector("#" + id); if (e && v != null) e.value = v; };
  let espera = null;
  let ultima = 0;
  caja.addEventListener("input", () => {
    clearTimeout(espera);
    const t = caja.value.trim();
    if (t.length < 2) { poner(lista); return; }
    espera = setTimeout(async () => {
      const mia = ++ultima;
      try {
        const r = await api.get("/api/clientes", { texto: t });
        if (mia !== ultima) return;
        poner(lista, r.length === 0
          ? h("p", { class: "vacio-mini" }, "No hay un cliente así. Llená los datos y se guarda solo.")
          : r.slice(0, 6).map((c) => {
            const b = h("button", { type: "button", class: "cliente-hallado", role: "option" },
              h("strong", {}, c.nombre), h("span", {}, [c.telefono, c.direccion].filter(Boolean).join(" · ") || "Sin más datos"));
            b.addEventListener("click", () => {
              poner_("c-nombre", c.nombre); poner_("c-telefono", c.telefono); poner_("c-direccion", c.direccion); poner_("c-referencia", c.referencia);
              caja.value = ""; poner(lista);
            });
            return b;
          }));
      } catch { poner(lista); }
    }, 200);
  });
  return h("div", { class: "campo buscador-cliente" }, h("label", { for: "c-buscar" }, "¿Ya es cliente?"), caja, lista);
}

/** Nombre del cliente y, en delivery, los datos de entrega. */
export function abrirCliente() {
  const p = estado.pedido;
  if (!p) return;
  const d = document.getElementById("dlg-cliente");
  const esDelivery = p.tipo === "Delivery";
  const form = h("form", { class: "dialogo", novalidate: true },
    cabecera("cliente-titulo", esDelivery ? "Datos de entrega" : "Cliente",
      esDelivery ? "Se imprimen en la factura y se ven en el tablero de delivery." : "Opcional. Sale impreso en la factura.", d),
    buscadorClientes(d),
    campo("Nombre del cliente", "c-nombre", p.nombreCliente, { maxlength: 80, autocomplete: "off" }),
    esDelivery ? camposEntrega(p.entrega) : null,
    h("div", { class: "dialogo-pie" }, h("button", { type: "submit", class: "btn btn-miel btn-grande" }, "Guardar")));
  form.addEventListener("submit", async (ev) => {
    ev.preventDefault();
    try {
      estado.pedido = await api.put("/api/pedidos/" + p.id + "/cliente", leerCliente(d));
      d.close();
      avisarCambio();
    } catch (e) { avisar(e.message, "error"); }
  });
  poner(d, form);
  d.showModal();
}

function chipsModificadores(opciones, elegidos) {
  return h("div", { class: "notas-chips", role: "group", "aria-label": "Opciones del plato" },
    opciones.map((m) => h("button", { type: "button", class: "chip", "aria-pressed": String(elegidos.includes(m)), dataset: { mod: m } }, m)));
}

/** Opciones (sin cebolla, extra salsa…) y nota libre para la cocina. */
export function abrirNota(item) {
  const d = document.getElementById("dlg-nota");
  const opciones = estado.productosPorId.get(item.productoId)?.modificadores ?? [];
  const elegidos = (item.modificadores || "").split(",").map((s) => s.trim()).filter(Boolean);
  const chips = opciones.length ? chipsModificadores(opciones, elegidos) : null;
  chips?.addEventListener("click", (ev) => {
    const b = ev.target.closest("[data-mod]");
    if (b) b.setAttribute("aria-pressed", String(b.getAttribute("aria-pressed") !== "true"));
  });
  const nota = h("textarea", { class: "entrada", id: "n-nota", maxlength: 200, placeholder: "Ej.: sin cebolla, salsa aparte" });
  nota.value = item.nota ?? "";
  const form = h("form", { class: "dialogo" }, cabecera("nota-titulo", item.nombre, "Indicaciones para la cocina.", d),
    chips, h("div", { class: "campo" }, h("label", { for: "n-nota" }, "Nota"), nota),
    h("div", { class: "dialogo-pie" }, h("button", { type: "submit", class: "btn btn-miel btn-grande" }, "Guardar nota")));
  form.addEventListener("submit", (ev) => guardarNota(ev, d, item, chips, nota));
  poner(d, form);
  d.showModal();
}

async function guardarNota(ev, d, item, chips, nota) {
  ev.preventDefault();
  const mods = chips ? [...chips.querySelectorAll('[aria-pressed="true"]')].map((b) => b.dataset.mod) : [];
  try {
    estado.pedido = await api.put("/api/pedidos/" + estado.pedido.id + "/items/" + item.id + "/nota",
      { modificadores: mods.join(", "), nota: nota.value.trim() });
    d.close();
    avisarCambio();
  } catch (e) { avisar(e.message, "error"); }
}
