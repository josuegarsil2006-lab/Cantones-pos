// mapa.js — Los cuadritos de Mesas, Pedidos para llevar, Delivery y Pendientes.
// Cada cuadrito tiene su dibujo (mesa con sillas, bolsa, moto con caja, comanda) y un resumen chiquito de lo que lleva.
"use strict";
import { h, poner, cordobas, duracion, avisar } from "./dom.js";
import { api } from "./api.js";
import { estado, avisarCambio } from "./estado.js";
import { pedirTexto } from "./ui.js";
import { abrirCliente } from "./dialogos.js";

const NS = "http://www.w3.org/2000/svg";
const $ = (s) => document.querySelector(s);

function s(etiqueta, atributos = {}, ...hijos) {
  const el = document.createElementNS(NS, etiqueta);
  for (const [k, v] of Object.entries(atributos)) el.setAttribute(k, String(v));
  for (const hijo of hijos) el.append(hijo);
  return el;
}
const lienzo = (...hijos) => s("svg", { viewBox: "0 0 120 84", class: "dibujo", "aria-hidden": "true" }, ...hijos);

// ---------- Dibujos ----------

/** Mesa vista desde arriba: redonda con 4 sillas, o larga con sillas a los lados. */
export function dibujoMesa(sillas) {
  if (sillas > 4) {
    const por = Math.ceil(sillas / 2);
    const x = (i) => (por === 1 ? 60 : 30 + (i * 60) / (por - 1));
    const sillasSvg = Array.from({ length: por }, (_, i) => [
      s("rect", { class: "silla", x: x(i) - 8, y: 7, width: 16, height: 10, rx: 5 }),
      s("rect", { class: "silla", x: x(i) - 8, y: 67, width: 16, height: 10, rx: 5 })]).flat();
    return lienzo(...sillasSvg,
      s("rect", { class: "tapa", x: 12, y: 18, width: 96, height: 48, rx: 14 }),
      s("rect", { class: "aro", x: 18, y: 24, width: 84, height: 36, rx: 10 }),
      s("rect", { class: "mantel", x: 30, y: 37, width: 60, height: 10, rx: 5 }),
      s("circle", { class: "flor", cx: 60, cy: 42, r: 4 }));
  }
  return lienzo(
    s("rect", { class: "silla", x: 50, y: 4, width: 20, height: 11, rx: 6 }),
    s("rect", { class: "silla", x: 50, y: 69, width: 20, height: 11, rx: 6 }),
    s("rect", { class: "silla", x: 16, y: 31, width: 11, height: 22, rx: 6 }),
    s("rect", { class: "silla", x: 93, y: 31, width: 11, height: 22, rx: 6 }),
    s("circle", { class: "tapa", cx: 60, cy: 42, r: 28 }),
    s("circle", { class: "aro", cx: 60, cy: 42, r: 21 }),
    s("circle", { class: "mantel", cx: 60, cy: 42, r: 11 }),
    s("circle", { class: "flor", cx: 60, cy: 42, r: 4 }));
}

/** Bolsa de papel con asas, para los pedidos para llevar. */
export function dibujoBolsa() {
  return lienzo(
    s("path", { class: "asa", d: "M47 24c0-14 26-14 26 0", fill: "none" }),
    s("path", { class: "tapa", d: "M32 24h56l5 52a4 4 0 0 1-4 4H31a4 4 0 0 1-4-4Z" }),
    s("path", { class: "aro", d: "M32 24h56l1 10H31Z" }),
    s("rect", { class: "mantel", x: 46, y: 46, width: 28, height: 18, rx: 5 }),
    s("circle", { class: "flor", cx: 60, cy: 55, r: 4.5 }));
}

/** Moto repartidora con su caja de entregas atrás, para los delivery. */
export function dibujoMoto() {
  return lienzo(
    s("rect", { class: "tapa", x: 6, y: 14, width: 36, height: 30, rx: 7 }),
    s("rect", { class: "aro", x: 6, y: 14, width: 36, height: 9, rx: 5 }),
    s("circle", { class: "flor", cx: 24, cy: 33, r: 5 }),
    s("path", { class: "cuerpo", d: "M28 56Q28 44 42 44H68L76 30H86L93 56Z" }),
    s("rect", { class: "mantel", x: 40, y: 39, width: 28, height: 6, rx: 3 }),
    s("path", { class: "asa", d: "M80 30L77 20H92", fill: "none" }),
    s("circle", { class: "rueda", cx: 32, cy: 65, r: 12 }),
    s("circle", { class: "centro", cx: 32, cy: 65, r: 4.5 }),
    s("circle", { class: "rueda", cx: 94, cy: 65, r: 12 }),
    s("circle", { class: "centro", cx: 94, cy: 65, r: 4.5 }));
}

/** Papel de comanda con borde en dientes, para los pendientes. */
export function dibujoComanda() {
  return lienzo(
    s("path", { class: "tapa", d: "M32 8h56v62l-7 6-7-6-7 6-7-6-7 6-7-6-7 6-7-6Z" }),
    s("rect", { class: "mantel", x: 42, y: 18, width: 36, height: 7, rx: 3 }),
    s("rect", { class: "aro", x: 42, y: 32, width: 36, height: 5, rx: 2.5 }),
    s("rect", { class: "aro", x: 42, y: 43, width: 28, height: 5, rx: 2.5 }),
    s("rect", { class: "aro", x: 42, y: 54, width: 32, height: 5, rx: 2.5 }));
}

const DIBUJOS = { Mesa: (f) => dibujoMesa(f.sillas), ParaLlevar: dibujoBolsa, Delivery: dibujoMoto, Pendientes: dibujoComanda };
const ROTULO = { Mesa: "Mesa", ParaLlevar: "Pedido", Delivery: "Delivery", Pendientes: "Pendiente" };
export const TITULO_MAPA = { Mesa: "Mesas", ParaLlevar: "Pedidos para llevar", Delivery: "Delivery", Pendientes: "Pendientes de pago" };
const VACIO_MAPA = { Pendientes: "No hay pendientes. Cuando mandás una venta rápida a cocina sin cobrar, queda acá." };

// ---------- Fichas ----------

function estadoFicha(f, minutosAlerta) {
  if (!f.pedidoId) return "libre";
  if (f.minutos >= minutosAlerta) return "tarde";
  return f.cocina === "EnCocina" ? "cocina" : f.cocina === "Listo" ? "listo" : "abierta";
}

function sello(f) {
  if (!f.pedidoId || !f.platos) return null;
  if (f.cocina === "SinEnviar") return h("b", { class: "sello-cocina no", title: "Falta mandar a cocina" }, "!");
  return h("b", { class: "sello-cocina si", title: f.cocina === "Listo" ? "Listo en cocina" : "En cocina" }, "✓");
}

function resumen(f) {
  if (!f.pedidoId) return [h("span", { class: "ficha-libre" }, f.tipo === "Pendientes" ? "" : "Libre · tocá para abrir")];
  const lineas = [];
  if (f.cliente) lineas.push(h("strong", { class: "ficha-cliente" }, f.cliente));
  if (f.direccion) lineas.push(h("span", { class: "ficha-dato" }, f.direccion));
  lineas.push(h("span", { class: "ficha-dato" }, f.platos ? `${f.platos} ${f.platos === 1 ? "plato" : "platos"} · ${duracion(f.minutos) || "0 min"}` : "Sin platos · " + (duracion(f.minutos) || "0 min")));
  if (f.platos) lineas.push(h("span", { class: "ficha-total" }, cordobas(f.total)));
  return lineas;
}

function ficha(f, minutosAlerta) {
  const clase = estadoFicha(f, minutosAlerta);
  const rotulo = f.rotulo ?? `${ROTULO[f.tipo]} ${f.numero}`;
  const principal = h("button", { type: "button", class: "ficha-boton", dataset: { abrir: f.numero, pedido: f.pedidoId ?? "" },
    "aria-label": rotulo + (f.pedidoId ? ", ocupado" : ", libre") }, DIBUJOS[f.tipo](f),
    h("span", { class: "ficha-nombre" }, rotulo), h("span", { class: "ficha-resumen" }, resumen(f)));
  return h("div", { class: "ficha " + clase + (f.tipo === "Mesa" ? " mesa-ficha" : "") }, principal, sello(f),
    f.pedidoId ? h("button", { type: "button", class: "ficha-quitar", dataset: { quitar: f.pedidoId }, "aria-label": "Quitar " + rotulo, title: "Quitar" }, "✕") : null);
}

function deMesa(m) {
  return { tipo: "Mesa", numero: m.numero, sillas: m.sillas, pedidoId: m.pedidoId, cliente: m.nombreCliente, platos: m.platos, total: m.total,
    minutos: m.minutosAbierto ?? 0, cocina: m.estadoCocina };
}

function dePedido(p) {
  return { tipo: p.tipo === "VentaRapida" ? "Pendientes" : p.tipo, numero: p.numero, pedidoId: p.id, cliente: p.nombreCliente,
    direccion: p.entrega?.direccion, platos: p.items.reduce((t, i) => t + i.cantidad, 0), total: p.total, minutos: p.minutosAbierto, cocina: p.estadoCocina,
    rotulo: p.tipo === "VentaRapida" ? p.titulo : null };
}

function conLugares(tipo, total, pedidos) {
  const porNumero = new Map(pedidos.map((p) => [p.numero, dePedido(p)]));
  const maximo = Math.max(total, ...pedidos.map((p) => p.numero));
  return Array.from({ length: maximo }, (_, i) => porNumero.get(i + 1) ?? { tipo, numero: i + 1 });
}

/** Datos de las fichas del tipo elegido (Mesa, ParaLlevar, Delivery o Pendientes). */
async function cargarFichas(tipo) {
  if (tipo === "Mesa") return (await api.get("/api/mesas")).map(deMesa);
  const pedidos = await api.get("/api/pedidos");
  if (tipo === "Pendientes") return pedidos.filter((p) => p.tipo === "VentaRapida" && p.items.length).map(dePedido);
  const total = tipo === "ParaLlevar" ? estado.negocio.cuadritosLlevar ?? 16 : estado.negocio.cuadritosDelivery ?? 16;
  return conLugares(tipo, total, pedidos.filter((p) => p.tipo === tipo));
}

let ultimo = 0;

export async function pintarMapa() {
  const tipo = estado.tipo;
  const marca = ++ultimo;
  const fichas = await cargarFichas(tipo);
  if (marca !== ultimo || estado.modo !== "mapa") return;
  const alerta = estado.negocio.minutosAlerta || 60;
  const ocupadas = fichas.filter((f) => f.pedidoId).length;
  $("#grilla-mapa").className = "grilla-mapa tipo-" + tipo.toLowerCase();
  $("#leyenda-mapa").hidden = tipo === "Pendientes" && !fichas.length;
  $("#resumen-mapa").textContent = tipo === "Pendientes" ? `${ocupadas} por cobrar · ${cordobas(fichas.reduce((t, f) => t + (f.total || 0), 0))}`
    : `${ocupadas} de ${fichas.length} en uso`;
  poner($("#grilla-mapa"), fichas.length ? fichas.map((f) => ficha(f, alerta)) : h("p", { class: "vacio" }, VACIO_MAPA[tipo] ?? "Nada por aquí."));
}

// ---------- Acciones ----------

/** Abre un cuadrito: si ya tiene cuenta la carga, si no, la crea con ese número. */
async function abrirFicha(tipo, numero, pedidoId) {
  try {
    if (pedidoId) estado.pedido = await api.get("/api/pedidos/" + pedidoId);
    else estado.pedido = await api.post("/api/pedidos", { tipo, numeroMesa: numero });
    estado.tipo = estado.pedido.tipo;
    estado.modo = "menu";
    avisarCambio();
    if (estado.pedido.tipo === "Delivery" && !estado.pedido.entrega) abrirCliente();
  } catch (e) { avisar(e.message, "error"); }
}

async function quitarFicha(pedidoId) {
  try {
    const p = await api.get("/api/pedidos/" + pedidoId);
    const motivo = p.items.length
      ? await pedirTexto({ titulo: "¿Quitar " + p.titulo + "?", subtitulo: `Se cancelan ${cordobas(p.total)} en platos. Queda en la bitácora.`
        + (p.items.some((i) => i.cantidadEnviada > 0) ? " Tiene platos en cocina: pide PIN de gerente." : ""), etiqueta: "Motivo", minimo: 5, boton: "Quitar cuenta" })
      : "Cuenta vacía";
    if (!motivo) return;
    await api.post("/api/pedidos/" + pedidoId + "/anular", { motivo });
    if (estado.pedido?.id === pedidoId) estado.pedido = null;
    avisar("Cuenta quitada.");
    avisarCambio();
    await pintarMapa();
  } catch (e) { avisar(e.message, "error"); }
}

export function conectarMapa(enCola) {
  $("#grilla-mapa").addEventListener("click", (ev) => {
    const quitar = ev.target.closest("[data-quitar]");
    if (quitar) { enCola(() => quitarFicha(Number(quitar.dataset.quitar))); return; }
    const b = ev.target.closest("[data-abrir]");
    if (b) enCola(() => abrirFicha(estado.tipo, Number(b.dataset.abrir), b.dataset.pedido ? Number(b.dataset.pedido) : null));
  });
}
