// cuenta-acciones.js — "☰" de la cuenta: solo el descuento (con tope y motivo). Lo demás se quitó para que vender sea simple.
"use strict";
import { h, poner, cordobas, avisar } from "./dom.js";
import { api } from "./api.js";
import { estado, avisarCambio } from "./estado.js";
import { dialogo, campo, entrada, selector, vacio } from "./ui.js";

const opcion = (clave, titulo, detalle, clase = "") => h("button", { type: "button", dataset: { accion: clave }, class: clase || null },
  h("strong", {}, titulo), h("small", {}, detalle));

export function masAcciones() {
  const p = estado.pedido;
  if (!p) return;
  const n = estado.negocio;
  const opciones = h("div", { class: "menu-acciones" },
    n.permitirDescuentos ? opcion("descuento", p.montoDescuento ? "Cambiar descuento" : "Aplicar descuento", `Máximo ${n.descuentoMaximo}% · con motivo`) : null,
    p.montoDescuento ? opcion("quitar-descuento", "Quitar descuento", cordobas(p.montoDescuento)) : null);
  const d = dialogo({ titulo: "Más acciones", subtitulo: p.titulo, contenido: [opciones] });
  opciones.addEventListener("click", (ev) => {
    const b = ev.target.closest("[data-accion]");
    if (!b) return;
    d.close();
    ACCIONES[b.dataset.accion]().catch((e) => avisar(e.message, "error"));
  });
}

async function actualizar(promesa, mensaje) {
  estado.pedido = await promesa;
  avisarCambio();
  if (mensaje) avisar(mensaje, "exito");
}

function descuento() {
  const p = estado.pedido;
  const tipo = selector([["Porcentaje", "Porcentaje (%)"], ["Monto", "Monto fijo (C$)"]], p.tipoDescuento || "Porcentaje");
  const valor = entrada({ type: "number", min: 0, step: 1, inputmode: "decimal" }, p.valorDescuento || "");
  const motivo = entrada({ maxlength: 120, placeholder: "Ej.: cliente frecuente, cortesía, promoción" }, p.motivoDescuento || "");
  const vista = h("p", { class: "nota-campo" });
  const calcular = () => {
    const v = Number(valor.value || 0);
    const monto = tipo.value === "Porcentaje" ? (p.subtotal * v) / 100 : Math.min(v, p.subtotal);
    vista.textContent = `Descuento: ${cordobas(monto)} · Nuevo total: ${cordobas(p.subtotal - monto + p.costoEnvio)}`;
  };
  valor.addEventListener("input", calcular);
  tipo.addEventListener("change", calcular);
  calcular();
  dialogo({ titulo: "Descuento", subtitulo: `Subtotal ${cordobas(p.subtotal)}. Queda en la bitácora con el motivo.`,
    contenido: [h("div", { class: "formulario" }, campo("Tipo", tipo), campo("Valor", valor), h("div", { class: "completo" }, campo("Motivo", motivo)), h("div", { class: "completo" }, vista))],
    acciones: [{ texto: "Cancelar" }, { texto: "Aplicar descuento", clase: "btn-miel", accion: () =>
      actualizar(api.post(`/api/pedidos/${p.id}/descuento`, { tipo: tipo.value, valor: Number(valor.value || 0), motivo: motivo.value }), "Descuento aplicado.") }] });
  return Promise.resolve();
}

const ACCIONES = {
  descuento,
  "quitar-descuento": () => actualizar(api.borrar(`/api/pedidos/${estado.pedido.id}/descuento`), "Descuento quitado."),
};

export { vacio, poner };
