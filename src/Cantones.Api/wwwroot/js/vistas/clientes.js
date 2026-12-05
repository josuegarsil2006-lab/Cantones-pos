// vistas/clientes.js — Clientes de delivery: nombre, teléfono, dirección y referencia (se usan al tomar pedidos).
"use strict";
import { h, poner, formato, avisar } from "../dom.js";
import { api } from "../api.js";
import { cabeceraPagina, tarjeta, tabla, cargando, vacio, boton, dialogo, campo, entrada, confirmar } from "../ui.js";
import { cifra } from "./comun.js";

let ses = null;
let cuerpo = null;
let buscar = null;
let lista = [];

function editar(c = null) {
  const nombre = entrada({ maxlength: 120 }, c?.nombre || "");
  const telefono = entrada({ type: "tel", maxlength: 40, inputmode: "tel" }, c?.telefono || "");
  const direccion = h("textarea", { class: "entrada", rows: 2, maxlength: 300 });
  direccion.value = c?.direccion || "";
  const referencia = entrada({ maxlength: 300, placeholder: "Ej.: casa verde frente a la pulpería" }, c?.referencia || "");
  const notas = entrada({ maxlength: 300 }, c?.notas || "");
  const acciones = [{ texto: "Cancelar" }, { texto: "Guardar", clase: "btn-miel", accion: async () => {
    const datos = { nombre: nombre.value.trim(), telefono: telefono.value.trim(), direccion: direccion.value.trim(), referencia: referencia.value.trim(), notas: notas.value.trim() };
    if (c) await api.put("/api/clientes/" + c.id, datos); else await api.post("/api/clientes", datos);
    avisar("Cliente guardado.", "exito");
    await cargar();
  } }];
  if (c && ses.tiene("GestionarClientes")) acciones.splice(1, 0, { texto: "Eliminar", clase: "btn-peligro", accion: async () => {
    if (!(await confirmar("Eliminar cliente", `¿Eliminar a ${c.nombre}? Sus facturas viejas no se tocan.`, "Eliminar"))) return false;
    await api.borrar("/api/clientes/" + c.id);
    avisar("Cliente eliminado.", "exito");
    await cargar();
  } });
  dialogo({ titulo: c ? c.nombre : "Nuevo cliente", subtitulo: c ? `${c.totalPedidos} pedidos · cliente desde ${formato.fecha(c.fechaCreacion)}` : "Para los pedidos a domicilio.",
    contenido: [h("div", { class: "formulario" }, campo("Nombre", nombre), campo("Teléfono", telefono),
      h("div", { class: "completo" }, campo("Dirección", direccion)), h("div", { class: "completo" }, campo("Referencia", referencia)),
      h("div", { class: "completo" }, campo("Notas", notas)))], acciones });
  setTimeout(() => nombre.focus(), 60);
}

function pintar() {
  const conPedidos = lista.filter((c) => c.totalPedidos > 0);
  if (!lista.length && !buscar.value.trim()) {
    poner(cuerpo, vacio("Todavía no hay clientes guardados.", "usuarios"),
      ses.tiene("ConfigurarSistema") ? h("div", { class: "acciones" },
        boton("Traer clientes del respaldo", "btn-miel", () => document.dispatchEvent(new CustomEvent("ir-a", { detail: "red" })), "subir")) : null);
    return;
  }
  poner(cuerpo,
    h("div", { class: "kpis tres" },
      cifra("Clientes", formato.numero(lista.length), buscar.value ? "con esa búsqueda" : "guardados", { destacado: true, nombreIcono: "usuarios" }),
      cifra("Con pedidos", formato.numero(conPedidos.length), "han pedido al menos una vez", { nombreIcono: "delivery" }),
      cifra("Pedidos", formato.numero(lista.reduce((a, c) => a + c.totalPedidos, 0)), "en total", { nombreIcono: "facturas" })),
    tarjeta(null, tabla([
      { titulo: "Nombre", valor: (c) => h("strong", {}, c.nombre) },
      { titulo: "Teléfono", valor: (c) => c.telefono || "—" },
      { titulo: "Dirección", valor: (c) => h("span", {}, c.direccion || "—", c.referencia ? h("small", { class: "bloque" }, c.referencia) : null), clase: "ocultar-movil" },
      { titulo: "Pedidos", valor: (c) => formato.numero(c.totalPedidos), clase: "der" },
      { titulo: "Último pedido", valor: (c) => (c.fechaUltimoPedido ? formato.fecha(c.fechaUltimoPedido) : "—"), clase: "ocultar-movil" },
    ], lista, { alClic: editar, vacio: buscar.value ? "Ningún cliente coincide." : "Todavía no hay clientes. Tocá «Nuevo cliente»." })));
}

async function cargar() {
  try {
    lista = await api.get("/api/clientes", { texto: buscar.value.trim() });
    pintar();
  } catch (e) {
    poner(cuerpo, vacio(e.message, "escudo"));
  }
}

export async function montar(seccion, sesion) {
  ses = sesion;
  buscar = h("input", { type: "search", class: "entrada", placeholder: "Buscar por nombre o teléfono…", "aria-label": "Buscar cliente" });
  let espera = null;
  buscar.addEventListener("input", () => { clearTimeout(espera); espera = setTimeout(cargar, 250); });
  cuerpo = h("div", { class: "pila" }, cargando());
  poner(seccion, h("div", { class: "pagina" },
    cabeceraPagina("Clientes", "Todos los clientes guardados. Buscá por nombre o teléfono; tocá uno para editarlo.", buscar, boton("Nuevo cliente", "btn-miel", () => editar(), "mas")), cuerpo));
}

export async function mostrar() {
  await cargar();
}
