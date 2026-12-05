// graficos.js — Gráficos SVG propios (barras, área, dona y barras horizontales). Sin librerías externas.
"use strict";
import { h, cordobas } from "./dom.js";

const NS = "http://www.w3.org/2000/svg";
const COLORES = ["c1", "c2", "c3", "c4", "c5", "c6"];
const HEX = ["#E8A317", "#C45C00", "#5F8A3A", "#2D6A8F", "#7A6552", "#C0392B"];

function s(etiqueta, atributos = {}, ...hijos) {
  const el = document.createElementNS(NS, etiqueta);
  for (const [k, v] of Object.entries(atributos)) if (v !== null && v !== undefined) el.setAttribute(k, String(v));
  for (const hijo of hijos.flat()) if (hijo) el.append(hijo instanceof Node ? hijo : document.createTextNode(String(hijo)));
  return el;
}

function corto(n) {
  if (n >= 1e6) return (n / 1e6).toFixed(1) + "M";
  if (n >= 1e3) return (n / 1e3).toFixed(n >= 1e4 ? 0 : 1) + "k";
  return String(Math.round(n));
}

function escala(serie, conComparacion) {
  const max = Math.max(100, ...serie.map((p) => Math.max(p.valor, conComparacion ? p.comparacion || 0 : 0)));
  const paso = Math.pow(10, Math.floor(Math.log10(max)));
  return Math.ceil(max / paso) * paso;
}

function ejes(svg, ancho, alto, m, tope) {
  for (let i = 0; i <= 4; i++) {
    const y = m.arriba + (alto - m.arriba - m.abajo) * (1 - i / 4);
    svg.append(s("line", { class: "eje", x1: m.izq, x2: ancho - 8, y1: y, y2: y }));
    svg.append(s("text", { x: m.izq - 8, y: y + 4, "text-anchor": "end" }, corto((tope * i) / 4)));
  }
}

/** Barras verticales con comparación opcional (gris) al lado. */
export function barras(serie, { alto = 220, comparacion = false, titulo = "Gráfico de barras" } = {}) {
  const ancho = 640, m = { izq: 44, abajo: 26, arriba: 10 };
  const tope = escala(serie, comparacion);
  const svg = s("svg", { class: "grafico", viewBox: `0 0 ${ancho} ${alto}`, role: "img", "aria-label": titulo });
  ejes(svg, ancho, alto, m, tope);
  const zona = (ancho - m.izq - 8) / Math.max(1, serie.length);
  const anchoBarra = Math.min(34, zona * (comparacion ? 0.36 : 0.6));
  const util = alto - m.arriba - m.abajo;
  serie.forEach((p, i) => {
    const x = m.izq + zona * i + zona / 2;
    const alturaV = (p.valor / tope) * util;
    if (comparacion) {
      const alturaC = ((p.comparacion || 0) / tope) * util;
      svg.append(s("rect", { class: "barra comparacion", x: x - anchoBarra - 1, y: alto - m.abajo - alturaC, width: anchoBarra, height: alturaC, rx: 4 },
        s("title", {}, `${p.etiqueta} (comparación): ${cordobas(p.comparacion || 0)}`)));
    }
    svg.append(s("rect", { class: "barra", x: comparacion ? x + 1 : x - anchoBarra / 2, y: alto - m.abajo - alturaV, width: anchoBarra, height: alturaV, rx: 4 },
      s("title", {}, `${p.etiqueta}: ${cordobas(p.valor)}`)));
    svg.append(s("text", { x, y: alto - 8, "text-anchor": "middle" }, p.etiqueta));
  });
  return svg;
}

/** Área con línea (ventas por hora) y la comparación punteada. */
export function area(serie, { alto = 220, titulo = "Gráfico de área" } = {}) {
  const ancho = 640, m = { izq: 44, abajo: 26, arriba: 12 };
  const tope = escala(serie, true);
  const svg = s("svg", { class: "grafico", viewBox: `0 0 ${ancho} ${alto}`, role: "img", "aria-label": titulo });
  ejes(svg, ancho, alto, m, tope);
  const paso = (ancho - m.izq - 20) / Math.max(1, serie.length - 1);
  const punto = (v, i) => [m.izq + 6 + paso * i, alto - m.abajo - (v / tope) * (alto - m.arriba - m.abajo)];
  const ruta = (valores) => valores.map((v, i) => (i ? "L" : "M") + punto(v, i).join(",")).join(" ");
  const actuales = serie.map((p) => p.valor);
  const base = alto - m.abajo;
  svg.append(s("path", { class: "area", d: `${ruta(actuales)} L${punto(0, serie.length - 1)[0]},${base} L${m.izq + 6},${base} Z` }));
  svg.append(s("path", { class: "linea comparacion", d: ruta(serie.map((p) => p.comparacion || 0)) }));
  svg.append(s("path", { class: "linea", d: ruta(actuales) }));
  serie.forEach((p, i) => {
    const [x, y] = punto(p.valor, i);
    if (p.valor > 0) svg.append(s("circle", { class: "punto", cx: x, cy: y, r: 3.5 }, s("title", {}, `${p.etiqueta}: ${cordobas(p.valor)}`)));
    svg.append(s("text", { x, y: alto - 8, "text-anchor": "middle" }, p.etiqueta));
  });
  return svg;
}

/** Dona (pastel con hueco) con la lista de porcentajes al lado. */
export function dona(porciones, { titulo = "Gráfico de dona" } = {}) {
  const total = porciones.reduce((a, p) => a + p.valor, 0);
  const svg = s("svg", { class: "grafico", viewBox: "0 0 120 120", role: "img", "aria-label": titulo });
  const r = 46, c = 2 * Math.PI * r;
  let acumulado = 0;
  svg.append(s("circle", { cx: 60, cy: 60, r, fill: "none", stroke: "var(--crema-2)", "stroke-width": 18 }));
  porciones.forEach((p, i) => {
    const largo = total ? (p.valor / total) * c : 0;
    svg.append(s("circle", { cx: 60, cy: 60, r, fill: "none", stroke: HEX[i % HEX.length], "stroke-width": 18,
      "stroke-dasharray": `${largo} ${c - largo}`, "stroke-dashoffset": -acumulado, transform: "rotate(-90 60 60)" },
    s("title", {}, `${p.etiqueta}: ${cordobas(p.valor)}`)));
    acumulado += largo;
  });
  svg.append(s("text", { x: 60, y: 58, "text-anchor": "middle", class: "valor-barra" }, corto(total)));
  svg.append(s("text", { x: 60, y: 72, "text-anchor": "middle" }, "C$ total"));
  const lista = h("div", { class: "dona-lista" }, porciones.map((p, i) => h("div", {},
    h("i", { class: COLORES[i % COLORES.length] }), h("span", {}, p.etiqueta), h("b", {}, total ? Math.round((p.valor * 100) / total) + "%" : "0%"),
    h("small", {}, cordobas(p.valor)))));
  return h("div", { class: "dona" }, svg, lista);
}

/** Barras horizontales (ranking de platos por dinero). Las barras son SVG: nada de estilos en línea. */
export function barrasH(porciones) {
  const max = Math.max(1, ...porciones.map((p) => p.valor));
  return h("div", { class: "barras-h" }, porciones.map((p) => {
    const pista = s("svg", { class: "pista", viewBox: "0 0 100 8", preserveAspectRatio: "none", "aria-hidden": "true" },
      s("rect", { x: 0, y: 0, width: 100, height: 8, rx: 4, fill: "var(--crema-2)" }),
      s("rect", { x: 0, y: 0, width: Math.max(2, (p.valor * 100) / max), height: 8, rx: 4, fill: "url(#degradado-barra)" }));
    return h("div", { class: "barra-h" }, h("span", {}, p.etiqueta), h("b", {}, cordobas(p.valor)), pista);
  }), degradado());
}

function degradado() {
  return s("svg", { width: 0, height: 0, "aria-hidden": "true", class: "sr-only" },
    s("defs", {}, s("linearGradient", { id: "degradado-barra", x1: 0, x2: 1, y1: 0, y2: 0 },
      s("stop", { offset: "0%", "stop-color": "#E8A317" }), s("stop", { offset: "100%", "stop-color": "#C45C00" }))));
}

/** Pastel de verdad (sin hueco): cada porción con su color, y la lista con monto y porcentaje. */
export function pastel(porciones, { titulo = "Gráfico de pastel" } = {}) {
  const validas = porciones.filter((p) => p.valor > 0);
  const total = validas.reduce((a, p) => a + p.valor, 0);
  const svg = s("svg", { class: "grafico pastel", viewBox: "0 0 120 120", role: "img", "aria-label": titulo });
  if (!total) svg.append(s("circle", { cx: 60, cy: 60, r: 54, fill: "var(--crema-2)" }));
  else if (validas.length === 1) svg.append(s("circle", { cx: 60, cy: 60, r: 54, fill: HEX[0] }, s("title", {}, `${validas[0].etiqueta}: ${cordobas(total)}`)));
  else {
    let inicio = -Math.PI / 2;
    validas.forEach((p, i) => {
      const angulo = (p.valor / total) * Math.PI * 2;
      svg.append(s("path", { d: rebanada(inicio, inicio + angulo), fill: HEX[i % HEX.length], stroke: "var(--blanco)", "stroke-width": 1.2 },
        s("title", {}, `${p.etiqueta}: ${cordobas(p.valor)} (${Math.round((p.valor * 100) / total)}%)`)));
      inicio += angulo;
    });
  }
  const lista = h("div", { class: "dona-lista" }, validas.map((p, i) => h("div", {},
    h("i", { class: COLORES[i % COLORES.length] }), h("span", {}, p.etiqueta), h("b", {}, Math.round((p.valor * 100) / total) + "%"),
    h("small", {}, cordobas(p.valor)))));
  return h("div", { class: "dona" }, svg, lista);
}

function rebanada(a, b) {
  const r = 54, cx = 60, cy = 60;
  const p1 = [cx + r * Math.cos(a), cy + r * Math.sin(a)];
  const p2 = [cx + r * Math.cos(b), cy + r * Math.sin(b)];
  const grande = b - a > Math.PI ? 1 : 0;
  return `M${cx},${cy} L${p1[0].toFixed(2)},${p1[1].toFixed(2)} A${r},${r} 0 ${grande} 1 ${p2[0].toFixed(2)},${p2[1].toFixed(2)} Z`;
}

/** Barras verticales con el valor más alto resaltado (como el Inicio del sistema anterior). */
export function barrasPico(serie, { alto = 240, titulo = "Gráfico de barras" } = {}) {
  const svg = barras(serie, { alto, titulo });
  const max = Math.max(0, ...serie.map((p) => p.valor));
  if (max <= 0) return svg;
  const i = serie.findIndex((p) => p.valor === max);
  const barra = svg.querySelectorAll("rect.barra")[i];
  if (barra) {
    barra.classList.add("pico");
    const x = Number(barra.getAttribute("x")) + Number(barra.getAttribute("width")) / 2;
    svg.append(s("text", { x, y: Math.max(12, Number(barra.getAttribute("y")) - 6), "text-anchor": "middle", class: "valor-barra" }, cordobas(max).replace("C$ ", "C$")));
  }
  return svg;
}
