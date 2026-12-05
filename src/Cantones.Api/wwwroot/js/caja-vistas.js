// caja-vistas.js — Arranque de las pantallas de operación: Ventas, Mesas y Cocina.
"use strict";
import { avisar } from "./dom.js";
import { api } from "./api.js";
import { estado, alCambiar, avisarCambio } from "./estado.js";
import { conectarVentas, pintarCategorias, pintarProductos, pintarCuenta } from "./ventas.js";
import { conectarCobro } from "./cobro.js";
import { conectarVistas, pintarCocina, sonarCocina } from "./vistas.js";
import { pintarMapa } from "./mapa.js";
import { prepararImpresion } from "./imprimir.js";

const $ = (s) => document.querySelector(s);
const PINTORES = { cocina: pintarCocina, ventas: async () => { if (estado.modo === "mapa") await pintarMapa(); } };
let actual = "";

function ponerContador(id, n) {
  const el = $(id);
  if (!el) return;
  el.textContent = String(n);
  el.hidden = !n;
}

async function refrescarContadores() {
  try {
    const [pedidos, cocina] = await Promise.all([api.get("/api/pedidos"), api.get("/api/cocina")]);
    const cuenta = (f) => pedidos.filter(f).length;
    const por = { Mesa: cuenta((p) => p.tipo === "Mesa"), ParaLlevar: cuenta((p) => p.tipo === "ParaLlevar"), Delivery: cuenta((p) => p.tipo === "Delivery"),
      Pendientes: cuenta((p) => p.tipo === "VentaRapida" && p.items.length) };
    for (const [tipo, n] of Object.entries(por)) {
      const el = $(`[data-cuenta="${tipo}"]`);
      if (el) { el.textContent = String(n); el.hidden = !n; }
    }
    ponerContador("#cnt-cocina", cocina.filter((p) => p.estadoCocina === "EnCocina").length);
  } catch { /* sin conexión: el indicador de línea ya lo muestra */ }
}

async function refrescarPedidoActual() {
  if (!estado.pedido || document.querySelector("dialog[open]")) return;
  try {
    const p = await api.get("/api/pedidos/" + estado.pedido.id);
    estado.pedido = p.pagado ? null : p;
  } catch { estado.pedido = null; }
  pintarCuenta();
}

async function refrescarVista() {
  const pintor = PINTORES[actual];
  if (!pintor) return;
  try { await pintor(); } catch (e) { if (e.estado !== 0) avisar(e.message, "error"); }
}

let pendiente = null;
function alServidor(ev) {
  const { tema, datos } = ev.detail;
  if (tema === "cocina" && actual === "cocina") sonarCocina();
  if (tema === "listo" && datos?.titulo && actual !== "cocina") avisar(`🔔 ${datos.titulo} está listo en cocina`, "exito");
  if (!["pedidos", "cocina", "listo"].includes(tema)) return;
  clearTimeout(pendiente);
  pendiente = setTimeout(() => { refrescarContadores(); refrescarVista(); refrescarPedidoActual(); }, 250);
}

export async function iniciarCaja(sesion) {
  const puedeVender = sesion.tiene("CrearVentas") || sesion.tiene("VerVentas");
  if (puedeVender) {
    const [negocio, menu] = await Promise.all([api.get("/api/negocio"), api.get("/api/menu")]);
    estado.negocio = negocio;
    estado.menu = { ...menu, productos: menu.productos ?? [], masVendidos: menu.masVendidos ?? [] };
    estado.productosPorId = new Map(menu.productos.map((p) => [p.id, p]));
    conectarVentas(sesion);
    conectarCobro();
    alCambiar(pintarCuenta);
    pintarCategorias();
    pintarProductos();
    prepararImpresion();
  }
  estado.usuario = sesion.perfil;
  conectarVistas();
  alCambiar(refrescarContadores);
  avisarCambio();
  document.addEventListener("servidor", alServidor);
  setInterval(() => { refrescarContadores(); refrescarVista(); }, 60000);
}

export async function mostrar(vista) {
  actual = vista;
  document.body.classList.toggle("en-cocina", vista === "cocina");
  await refrescarVista();
}
