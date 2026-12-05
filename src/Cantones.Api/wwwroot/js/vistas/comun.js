// vistas/comun.js — Piezas que comparten las pantallas de administración: rango de fechas, cifras y accesos.
"use strict";
import { h, icono, formato } from "../dom.js";
import { api } from "../api.js";

function iso(d) {
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, "0")}-${String(d.getDate()).padStart(2, "0")}`;
}

const ATAJOS = {
  hoy: () => { const d = new Date(); return [d, d]; },
  ayer: () => { const d = new Date(); d.setDate(d.getDate() - 1); return [d, d]; },
  semana: () => { const h2 = new Date(); const d = new Date(); d.setDate(d.getDate() - 6); return [d, h2]; },
  mes: () => { const h2 = new Date(); return [new Date(h2.getFullYear(), h2.getMonth(), 1), h2]; },
  anterior: () => { const h2 = new Date(); return [new Date(h2.getFullYear(), h2.getMonth() - 1, 1), new Date(h2.getFullYear(), h2.getMonth(), 0)]; },
};
const NOMBRES = { hoy: "Hoy", ayer: "Ayer", semana: "7 días", mes: "Este mes", anterior: "Mes pasado" };

/** Desde / Hasta con botones rápidos. alCambiar({ desde, hasta }) se llama al tocar un atajo o "Ver". */
export function rangoFechas(alCambiar, { inicial = "hoy", atajos = ["hoy", "ayer", "semana", "mes", "anterior"] } = {}) {
  const [d0, h0] = ATAJOS[inicial]();
  const desde = h("input", { type: "date", class: "entrada", id: "rf-desde-" + Math.random().toString(36).slice(2, 7), value: iso(d0) });
  const hasta = h("input", { type: "date", class: "entrada", id: "rf-hasta-" + Math.random().toString(36).slice(2, 7), value: iso(h0) });
  const chips = h("div", { class: "chips", role: "group", "aria-label": "Períodos rápidos" },
    atajos.map((a) => h("button", { type: "button", class: "chip", dataset: { atajo: a }, "aria-pressed": String(a === inicial) }, NOMBRES[a])));
  const ver = h("button", { type: "button", class: "btn btn-miel" }, "Ver");
  const avisar = () => alCambiar({ desde: desde.value, hasta: hasta.value });
  chips.addEventListener("click", (ev) => {
    const b = ev.target.closest("[data-atajo]");
    if (!b) return;
    const [d, hh] = ATAJOS[b.dataset.atajo]();
    desde.value = iso(d);
    hasta.value = iso(hh);
    for (const x of chips.children) x.setAttribute("aria-pressed", String(x === b));
    avisar();
  });
  ver.addEventListener("click", () => { for (const x of chips.children) x.setAttribute("aria-pressed", "false"); avisar(); });
  const nodo = h("div", { class: "rango-fechas" }, chips,
    h("div", { class: "fechas" }, h("label", { for: desde.id }, "Desde"), desde, h("label", { for: hasta.id }, "Hasta"), hasta, ver));
  return { nodo, valor: () => ({ desde: desde.value, hasta: hasta.value }) };
}

/** Cifra grande en tarjeta (KPI). */
export function cifra(titulo, valor, detalle = "", { destacado = false, tono = "", nombreIcono = null } = {}) {
  return h("article", { class: ["kpi", destacado ? "destacado" : "", tono].join(" ").trim() },
    nombreIcono ? h("span", { class: "icono-kpi" }, icono(nombreIcono)) : null,
    h("span", { class: "titulo" }, titulo), h("strong", { class: "valor" }, valor), detalle ? h("span", { class: "detalle" }, detalle) : null);
}

/** Texto del período para encabezados e impresión: "03 dic. 2026" o "01 dic. – 03 dic. 2026". */
export function textoPeriodo(desde, hasta) {
  return desde === hasta ? formato.fecha(desde) : `${formato.fecha(desde)} – ${formato.fecha(hasta)}`;
}

/** Tarjetas de acceso rápido a otras secciones. */
export function accesos(lista) {
  const cont = h("div", { class: "accesos" }, lista.map((a) => h("button", { type: "button", class: "acceso", dataset: { ir: a.vista } },
    h("span", { class: "icono-acceso" }, icono(a.icono)), h("span", {}, h("strong", {}, a.titulo), h("small", {}, a.texto)))));
  cont.addEventListener("click", (ev) => {
    const b = ev.target.closest("[data-ir]");
    if (b) document.dispatchEvent(new CustomEvent("ir-a", { detail: b.dataset.ir }));
  });
  return cont;
}

let ultimaPuerta = 0;

/**
 * Fiados y Morosos solo se abren con el PIN de gerencia (como en el sistema anterior).
 * Gerente y administrador pasan directo. Después de acertar, 5 minutos sin volver a pedirlo.
 */
export async function pasarPuertaDeGerencia(sesion) {
  if (sesion.tiene("Mandados") || Date.now() - ultimaPuerta < 300000) return true;
  try {
    await api.post("/api/pin/verificar", {});
    ultimaPuerta = Date.now();
    return true;
  } catch {
    return false;
  }
}
