// dom.js — Ayudantes para construir la pantalla sin innerHTML (todo texto va por textContent).
"use strict";

const SVG_NS = "http://www.w3.org/2000/svg";

/** Crea un elemento: h("button", { class: "btn", dataset: { id: 4 } }, "Texto", otroNodo). */
export function h(etiqueta, atributos = {}, ...hijos) {
  const el = document.createElement(etiqueta);
  aplicarAtributos(el, atributos);
  agregarHijos(el, hijos);
  return el;
}

function aplicarAtributos(el, atributos) {
  for (const [clave, valor] of Object.entries(atributos || {})) {
    if (valor === null || valor === undefined || valor === false) continue;
    if (clave === "dataset") Object.assign(el.dataset, valor);
    else if (clave === "text") el.textContent = valor;
    else if (valor === true) el.setAttribute(clave, "");
    else el.setAttribute(clave, String(valor));
  }
}

function agregarHijos(el, hijos) {
  for (const hijo of hijos.flat(Infinity)) {
    if (hijo === null || hijo === undefined || hijo === false) continue;
    el.append(hijo instanceof Node ? hijo : document.createTextNode(String(hijo)));
  }
}

/** Reemplaza el contenido de un contenedor. */
export function poner(contenedor, ...hijos) {
  contenedor.replaceChildren();
  agregarHijos(contenedor, hijos);
}

const TRAZOS = {
  ventas: ["M4 7h16l-1.5 11a2 2 0 0 1-2 1.7H7.5a2 2 0 0 1-2-1.7Z", "M9 7V5a3 3 0 0 1 6 0v2"],
  mesas: ["M3 10h18", "M5 10v9", "M19 10v9", "M8 6h8l2 4H6Z"],
  delivery: ["M3 7h11v9H3Z", "M14 10h4l3 3v3h-7", "M7 19a2 2 0 1 0 0-.1", "M17 19a2 2 0 1 0 0-.1"],
  cocina: ["M6 13a6 6 0 0 1 12 0Z", "M4 13h16", "M12 4v3", "M7 17h10v3H7Z"],
  facturas: ["M7 3h10v18l-2.5-1.5L12 21l-2.5-1.5L7 21Z", "M10 8h4", "M10 12h4"],
  salir: ["M15 4h3a2 2 0 0 1 2 2v12a2 2 0 0 1-2 2h-3", "M10 8l-4 4 4 4", "M6 12h10"],
  buscar: ["M11 18a7 7 0 1 0 0-14 7 7 0 0 0 0 14Z", "M20 20l-4-4"],
  persona: ["M12 12a4 4 0 1 0 0-8 4 4 0 0 0 0 8Z", "M4 21a8 8 0 0 1 16 0"],
  efectivo: ["M3 7h18v10H3Z", "M12 15a3 3 0 1 0 0-6 3 3 0 0 0 0 6Z", "M6 10v4", "M18 10v4"],
  dolar: ["M12 3v18", "M16 7.5c0-1.5-1.8-2.5-4-2.5s-4 1-4 3 2 2.6 4 3 4 1.2 4 3.2-1.8 2.8-4 2.8-4-1-4-2.5"],
  banco: ["M3 10l9-6 9 6", "M5 10v8", "M10 10v8", "M14 10v8", "M19 10v8", "M3 20h18"],
  tarjeta: ["M3 6h18v12H3Z", "M3 10h18", "M7 15h4"],
  check: ["M5 12.5l4.5 4.5L19 7.5"],
  cuenta: ["M6 3h12v18l-3-2-3 2-3-2-3 2Z", "M9 8h6", "M9 12h6"],
  fuego: ["M12 21c4 0 7-2.7 7-6.5 0-4-3-6-4-9.5-1.5 2-2 3.5-2 5-1-1-2-2.5-2-4.5C8 8 5 11 5 14.5 5 18.3 8 21 12 21Z"],
  imprimir: ["M7 9V3h10v6", "M5 17H3v-7h18v7h-2", "M7 14h10v7H7Z"],
  basura: ["M4 7h16", "M9 7V4h6v3", "M6 7l1 13h10l1-13"],
  nota: ["M5 4h14v16H5Z", "M8 9h8", "M8 13h6"],
  mas: ["M12 5v14", "M5 12h14"],
  inicio: ["M4 11l8-7 8 7", "M6 10v10h12V10", "M10 20v-6h4v6"],
  grafico: ["M4 20V10", "M10 20V4", "M16 20v-7", "M22 20H2"],
  caja: ["M3 8h18v12H3Z", "M7 8V5h10v3", "M3 13h18", "M11 16h2"],
  usuarios: ["M9 11a4 4 0 1 0 0-8 4 4 0 0 0 0 8Z", "M2 21a7 7 0 0 1 14 0", "M16 3.5a4 4 0 0 1 0 7.5", "M22 21a7 7 0 0 0-4-6.3"],
  escudo: ["M12 3l8 3v6c0 5-3.5 8-8 9-4.5-1-8-4-8-9V6Z", "M9 12l2 2 4-4"],
  ajustes: ["M12 15a3 3 0 1 0 0-6 3 3 0 0 0 0 6Z", "M19.4 15a1.6 1.6 0 0 0 .3 1.8l.1.1a2 2 0 1 1-2.8 2.8l-.1-.1a1.6 1.6 0 0 0-2.7 1.1V21a2 2 0 1 1-4 0v-.1a1.6 1.6 0 0 0-2.7-1.1l-.1.1a2 2 0 1 1-2.8-2.8l.1-.1A1.6 1.6 0 0 0 3.6 15H3a2 2 0 1 1 0-4h.1a1.6 1.6 0 0 0 1.1-2.7l-.1-.1a2 2 0 1 1 2.8-2.8l.1.1A1.6 1.6 0 0 0 9.7 4.4V3a2 2 0 1 1 4 0v.1a1.6 1.6 0 0 0 2.7 1.1l.1-.1a2 2 0 1 1 2.8 2.8l-.1.1a1.6 1.6 0 0 0-.3 1.8"],
  respaldo: ["M4 7c0-2 3.6-3 8-3s8 1 8 3-3.6 3-8 3-8-1-8-3Z", "M4 7v10c0 2 3.6 3 8 3s8-1 8-3V7", "M4 12c0 2 3.6 3 8 3s8-1 8-3"],
  actividad: ["M3 12h4l3-8 4 16 3-8h4"],
  campana: ["M6 17V11a6 6 0 0 1 12 0v6l2 2H4Z", "M10 21h4"],
  luna: ["M20 14.5A8 8 0 0 1 9.5 4 8 8 0 1 0 20 14.5Z"],
  llave: ["M15 9a4 4 0 1 0-4 4", "M11 13l-8 8", "M6 18l2 2", "M8 16l2 2"],
  lista: ["M8 6h13", "M8 12h13", "M8 18h13", "M3 6h.01", "M3 12h.01", "M3 18h.01"],
  flecha: ["M5 12h14", "M13 6l6 6-6 6"],
  tienda: ["M3 9l1.5-5h15L21 9", "M3 9h18v2a3 3 0 0 1-6 0 3 3 0 0 1-6 0 3 3 0 0 1-6 0Z", "M5 13v8h14v-8"],
  reloj: ["M12 21a9 9 0 1 0 0-18 9 9 0 0 0 0 18Z", "M12 7v5l3 2"],
  mundo: ["M12 21a9 9 0 1 0 0-18 9 9 0 0 0 0 18Z", "M3 12h18", "M12 3a14 14 0 0 1 0 18", "M12 3a14 14 0 0 0 0 18"],
  correo: ["M3 6h18v12H3Z", "M3 7l9 6 9-6"],
  paleta: ["M12 21a9 9 0 1 1 9-9c0 2-2 3-4 3h-2a2 2 0 0 0-1 3.7A2 2 0 0 1 12 21Z", "M7.5 11h.01", "M10 7h.01", "M15 7h.01"],
  candado: ["M5 11h14v10H5Z", "M8 11V7a4 4 0 0 1 8 0v4"],
  ojo: ["M2 12s4-7 10-7 10 7 10 7-4 7-10 7S2 12 2 12Z", "M12 15a3 3 0 1 0 0-6 3 3 0 0 0 0 6Z"],
  menu: ["M4 6h16", "M4 12h16", "M4 18h16"],
  dividir: ["M6 3v18", "M18 3v18", "M6 12h12"],
  mover: ["M5 9l-3 3 3 3", "M19 9l3 3-3 3", "M2 12h20"],
  "flecha-izq": ["M19 12H5", "M11 6l-6 6 6 6"],
  moto: ["M5 18a3 3 0 1 0 0-.01", "M19 18a3 3 0 1 0 0-.01", "M5 18l4-7h5l3 7", "M9 11l-1-3H6", "M14 11l2-4h3"],
  rayo: ["M13 2L4 14h7l-1 8 9-12h-7Z"],
  alerta: ["M12 3l10 18H2Z", "M12 10v5", "M12 18h.01"],
  cuadros: ["M4 4h7v7H4Z", "M13 4h7v7h-7Z", "M4 13h7v7H4Z", "M13 13h7v7h-7Z"],
  nube: ["M7 18h11a4 4 0 0 0 .5-8 6 6 0 0 0-11.6-1.5A4.5 4.5 0 0 0 7 18Z", "M12 11v6", "M9.5 13.5 12 11l2.5 2.5"],
  red: ["M5 9a10 10 0 0 1 14 0", "M8 12.5a5.5 5.5 0 0 1 8 0", "M12 17h.01"],
  subir: ["M12 16V4", "M7 9l5-5 5 5", "M4 20h16"],
  editar: ["M4 20h4L19 9l-4-4L4 16Z", "M13 7l4 4"],
  foto: ["M4 7h4l2-3h4l2 3h4v12H4Z", "M12 17a4 4 0 1 0 0-8 4 4 0 0 0 0 8Z"],
  porcentaje: ["M19 5L5 19", "M7 9a2 2 0 1 0 0-4 2 2 0 0 0 0 4Z", "M17 19a2 2 0 1 0 0-4 2 2 0 0 0 0 4Z"],
};

/** Icono de línea dibujado con SVG (sin archivos externos). */
export function icono(nombre, clase = "icono") {
  const svg = document.createElementNS(SVG_NS, "svg");
  svg.setAttribute("viewBox", "0 0 24 24");
  svg.setAttribute("class", clase);
  svg.setAttribute("aria-hidden", "true");
  for (const d of TRAZOS[nombre] || []) {
    const p = document.createElementNS(SVG_NS, "path");
    p.setAttribute("d", d);
    svg.append(p);
  }
  return svg;
}

const FORMATO = new Intl.NumberFormat("es-NI", { minimumFractionDigits: 2, maximumFractionDigits: 2 });

/** C$ 1,250.00 */
export function cordobas(valor) {
  return "C$ " + FORMATO.format(Number(valor) || 0);
}

/** Muestra un aviso corto abajo a la derecha. tipo: "", "error", "exito". Si el mismo aviso ya está, no lo repite. */
export function avisar(texto, tipo = "", ms = null) {
  let caja = document.querySelector(".avisos");
  if (!caja) {
    caja = h("div", { class: "avisos", role: "status", "aria-live": "polite" });
    document.body.append(caja);
  }
  if ([...caja.children].some((a) => a.textContent === texto)) return;
  const aviso = h("div", { class: ("aviso " + tipo).trim() }, texto);
  caja.append(aviso);
  setTimeout(() => aviso.remove(), ms ?? (tipo === "error" ? 5200 : 3200));
}

/** Minutos a texto corto: 5 min, 1 h 20. */
export function duracion(minutos) {
  if (minutos === null || minutos === undefined) return "";
  if (minutos < 60) return minutos + " min";
  return Math.floor(minutos / 60) + " h " + String(minutos % 60).padStart(2, "0");
}

const FECHA = new Intl.DateTimeFormat("es-NI", { day: "2-digit", month: "short", year: "numeric" });
const FECHA_HORA = new Intl.DateTimeFormat("es-NI", { day: "2-digit", month: "short", hour: "numeric", minute: "2-digit" });
const HORA = new Intl.DateTimeFormat("es-NI", { hour: "numeric", minute: "2-digit" });

/** Fechas del servidor (hora de Nicaragua, sin zona) mostradas tal cual, sin correrlas. */
function leerFecha(texto) {
  if (!texto) return null;
  const [d, t = "00:00:00"] = String(texto).split("T");
  const [a, m, dia] = d.split("-").map(Number);
  const [hh, mm, ss] = t.split(":").map((x) => parseFloat(x));
  return new Date(a, m - 1, dia, hh || 0, mm || 0, Math.floor(ss || 0));
}

export const formato = {
  fecha: (t) => (leerFecha(t) ? FECHA.format(leerFecha(t)) : "—"),
  fechaHora: (t) => (leerFecha(t) ? FECHA_HORA.format(leerFecha(t)) : "—"),
  hora: (t) => (leerFecha(t) ? HORA.format(leerFecha(t)) : "—"),
  numero: (n) => new Intl.NumberFormat("es-NI").format(Number(n) || 0),
  dolares: (n) => "US$ " + FORMATO.format(Number(n) || 0),
  porcentaje: (n) => (Number(n) || 0).toFixed(1).replace(/\.0$/, "") + "%",
  bytes: (b) => (b > 1e9 ? (b / 1e9).toFixed(1) + " GB" : b > 1e6 ? (b / 1e6).toFixed(1) + " MB" : Math.round((b || 0) / 1e3) + " KB"),
  hoyIso: () => {
    const d = new Date();
    return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, "0")}-${String(d.getDate()).padStart(2, "0")}`;
  },
};
