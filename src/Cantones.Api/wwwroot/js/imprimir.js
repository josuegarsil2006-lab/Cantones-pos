// imprimir.js — Imprime facturas y comandas con el mismo formato del sistema anterior (80 mm).
"use strict";
import { api } from "./api.js";

let listo = null;

function marco() {
  const iframe = document.getElementById("marco-impresion");
  if (!listo) {
    listo = new Promise((resolver) => {
      iframe.addEventListener("load", () => resolver(iframe), { once: true });
      iframe.src = "/ticket.html?modo=impresion";
    });
  }
  return listo;
}

// Candados contra impresiones dobles: una sola impresión a la vez, y el mismo papel no sale dos veces seguidas.
let fila = Promise.resolve();
let ultimoPapel = "";
let ultimaHora = 0;
const SEGUNDOS_SIN_REPETIR = 6000;

function enFila(trabajo) {
  const siguiente = fila.then(trabajo, trabajo);
  fila = siguiente.catch(() => {});
  return siguiente;
}

/** Pinta el documento en el marco oculto y abre la impresión del navegador (sin repetir el mismo papel por accidente). */
export function imprimirDocumento(documento) {
  return enFila(async () => {
    const huella = JSON.stringify(documento);
    const ahora = Date.now();
    if (huella === ultimoPapel && ahora - ultimaHora < SEGUNDOS_SIN_REPETIR) return;
    ultimoPapel = huella;
    ultimaHora = ahora;
    const iframe = await marco();
    const ventana = iframe.contentWindow;
    ventana.pintarDocumento(documento);
    ventana.focus();
    ventana.print();
    ultimaHora = Date.now();
  });
}

export async function imprimirFactura(facturaId, reimpresion = false) {
  const documento = await api.get("/api/facturas/" + facturaId + "/ticket", reimpresion ? { reimpresion: "true" } : undefined);
  await imprimirDocumento(documento);
}

/** Cuenta para enseñar al cliente antes de cobrar. */
export async function imprimirPrefactura(pedidoId) {
  await imprimirDocumento(await api.get("/api/pedidos/" + pedidoId + "/prefactura"));
}

/** Papelito del repartidor (solo facturas de delivery). */
export async function imprimirHojaEntrega(facturaId) {
  await imprimirDocumento(await api.get("/api/facturas/" + facturaId + "/entrega"));
}

/** Página de prueba para revisar que la impresora de caja funciona. */
export async function imprimirPrueba(nombreNegocio, impresora) {
  const l = (texto, puntos = 8.5, centrado = true) => ({ texto, derecha: null, puntos, centrado, esSeparador: false, negrita: true });
  await imprimirDocumento({ tipo: "factura", titulo: "Prueba de impresión", lineas: [
    l(nombreNegocio, 9.5), l("PRUEBA DE IMPRESIÓN", 10), { texto: "", derecha: null, puntos: 8, centrado: false, esSeparador: true, negrita: true },
    l("Impresora: " + (impresora || "predeterminada"), 8), l(new Date().toLocaleString("es-NI"), 8), l("Si ves esto bien, la impresora funciona.", 8.5) ] });
}

/** Carga el marco con anticipación para que la primera impresión sea inmediata. */
export function prepararImpresion() {
  marco();
}
