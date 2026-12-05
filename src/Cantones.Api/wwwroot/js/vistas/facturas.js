// vistas/facturas.js — Facturas: búsqueda, filtros, detalle, reimpresión (marcada COPIA) y anulación con motivo y PIN.
"use strict";
import { h, poner, cordobas, formato, avisar } from "../dom.js";
import { api } from "../api.js";
import { cabeceraPagina, tarjeta, tabla, paginacion, cargando, campo, entrada, selector, dialogo, pedirTexto, etiquetaEstado, alServidor } from "../ui.js";
import { imprimirFactura, imprimirHojaEntrega } from "../imprimir.js";

let ses = null;
let filtros = null;
let resultado = null;
let totales = null;
const f = { pagina: 1 };

/** El cajero solo ve y reimprime: sin totales de ventas, sin filtros de gerencia y sin anular. */
const soloVer = () => !ses.tiene("AnularFacturas");

function controles() {
  const texto = entrada({ type: "search", placeholder: "Número, cliente, empleado u orden" });
  const desde = entrada({ type: "date" }, formato.hoyIso());
  const hasta = entrada({ type: "date" }, formato.hoyIso());
  const metodo = selector([["", "Todos"], ["EfectivoCordobas", "Efectivo"], ["EfectivoDolares", "Dólares"], ["Transferencia", "Transferencia"], ["Tarjeta", "Tarjeta"]]);
  const tipo = selector([["", "Todos"], ["Mesa", "Mesa"], ["ParaLlevar", "Para llevar"], ["Delivery", "Delivery"], ["VentaRapida", "Venta rápida"]]);
  const estadoF = selector([["", "Todas"], ["vigentes", "Vigentes"], ["pendientes", "Pendientes de pago"], ["anuladas", "Anuladas"]]);
  const leer = () => Object.assign(f, { texto: texto.value.trim(), desde: desde.value, hasta: hasta.value, metodo: metodo.value, tipo: tipo.value, estado: estadoF.value, pagina: 1 });
  let espera = null;
  texto.addEventListener("input", () => { clearTimeout(espera); espera = setTimeout(() => { leer(); cargar(); }, 300); });
  for (const c of [desde, hasta, metodo, tipo, estadoF]) c.addEventListener("change", () => { leer(); cargar(); });
  leer();
  if (soloVer()) return h("div", { class: "filtros" }, h("div", { class: "campo ancho" }, campo("Buscar", texto)), campo("Desde", desde), campo("Hasta", hasta));
  return h("div", { class: "filtros" }, h("div", { class: "campo ancho" }, campo("Buscar", texto)), campo("Desde", desde), campo("Hasta", hasta),
    campo("Pago", metodo), campo("Tipo", tipo), campo("Estado", estadoF));
}

const COLUMNAS = [
  { titulo: "N.º", valor: (x) => h("strong", {}, String(x.id).padStart(5, "0")) },
  { titulo: "Fecha", valor: (x) => formato.fechaHora(x.fecha), clase: "ocultar-movil" },
  { titulo: "Orden", valor: (x) => x.titulo + (x.cliente ? " · " + x.cliente : "") },
  { titulo: "Cobró", valor: (x) => x.cobradoPor || x.empleado, clase: "ocultar-movil" },
  { titulo: "Pago", valor: (x) => x.metodo, clase: "ocultar-movil" },
  { titulo: "Estado", valor: (x) => x.anulada ? etiquetaEstado("Anulada", "rojo") : x.pendiente ? etiquetaEstado("Pendiente de pago", "ambar")
    : x.reimpresiones ? etiquetaEstado(`${x.reimpresiones} copia(s)`, "azul") : etiquetaEstado("Pagada", "verde"), clase: "estado-celda" },
  { titulo: "Total", valor: (x) => cordobas(x.total), clase: "der fuerte" },
];

function pintarTotales(t) {
  const cifra = (titulo, valor) => h("div", { class: "cifra" }, h("span", {}, titulo), h("strong", {}, valor));
  poner(totales, cifra("Vendido", cordobas(t.vendido)), cifra("Facturas vigentes", formato.numero(t.cantidad)),
    cifra("Ticket promedio", cordobas(t.cantidad ? t.vendido / t.cantidad : 0)), cifra("Descuentos", cordobas(t.descuentos)),
    cifra("Anuladas", `${t.anuladas} · ${cordobas(t.montoAnulado)}`));
}

async function cargar() {
  poner(resultado, cargando());
  try {
    const r = await api.get("/api/facturas", { texto: f.texto, desde: f.desde, hasta: f.hasta, metodo: f.metodo, tipo: f.tipo, estado: f.estado, pagina: f.pagina, porPagina: 25 });
    if (!soloVer()) pintarTotales(r.totales);
    poner(resultado, tabla(COLUMNAS, r.elementos, { alClic: (x) => (soloVer() ? verFactura(x) : detalle(x.id)), claseFila: (x) => (x.anulada ? "anulada" : ""), vacio: "No hay facturas con esos filtros." }),
      paginacion(r.pagina, r.total, r.porPagina, (p) => { f.pagina = p; cargar(); }));
  } catch (e) { avisar(e.message, "error"); }
}

function lineas(d) {
  const fila = (a, b, extra = null) => h("div", {}, h("span", {}, a, extra), h("b", {}, b));
  return h("div", { class: "detalle-lineas" },
    d.items.map((i) => fila(`${i.cantidad} × ${i.nombre}`, cordobas(i.subtotal), i.modificadores || i.nota ? h("small", {}, [i.modificadores, i.nota].filter(Boolean).join(" · ")) : null)),
    d.descuento ? fila("Descuento", "− " + cordobas(d.descuento), h("small", {}, `${d.motivoDescuento || ""} · autorizó ${d.descuentoAutorizadoPor || "—"}`)) : null,
    d.costoEnvio ? fila("Envío", cordobas(d.costoEnvio)) : null,
    fila("TOTAL", cordobas(d.resumen.total)),
    d.resumen.pendiente ? fila("PENDIENTE DE PAGO", cordobas(d.resumen.total), h("small", {}, "Se cobra en Fiados")) : null,
    d.pagos.map((p) => fila(`Pago: ${p.metodo}`, cordobas(p.aplicado), p.cambio ? h("small", {}, `Recibido ${cordobas(p.recibido)} · vuelto ${cordobas(p.cambio)}`) : null)),
    d.entrega ? fila("Entregar a", d.resumen.cliente || "—", h("small", {}, [d.entrega.telefono, d.entrega.direccion, d.entrega.referencia].filter(Boolean).join(" · "))) : null);
}

/** Vista de la factura tal cual sale impresa (quién atendió, cómo pagó, todo), con reimpresión. */
async function verFactura(x) {
  const marco = h("iframe", { class: "marco-ticket", src: "/ticket.html?modo=vista&factura=" + x.id, title: "Factura " + String(x.id).padStart(5, "0") });
  const acciones = [{ texto: "Cerrar" }];
  if (ses.tiene("ReimprimirFacturas")) acciones.push({ texto: "Reimprimir (copia)", clase: "btn-miel", accion: () => imprimirFactura(x.id, true).then(() => avisar("Se mandó la copia a imprimir.", "exito")) });
  if (x.tipo === "Delivery" && ses.tiene("ReimprimirFacturas")) acciones.push({ texto: "Hoja de entrega", accion: () => imprimirHojaEntrega(x.id) });
  dialogo({ titulo: `Factura ${String(x.id).padStart(5, "0")}`, subtitulo: `${formato.fechaHora(x.fecha)} · ${x.titulo} · atendió ${x.cobradoPor || x.empleado}`,
    clase: "dlg-ticket", contenido: [marco], acciones });
}

async function detalle(id) {
  const d = await api.get("/api/facturas/" + id);
  const r = d.resumen;
  const anulacion = r.anulada ? h("div", { class: "alerta critico" }, h("i"), h("div", {}, h("strong", {}, "Factura anulada " + formato.fechaHora(d.fechaAnulacion)),
    h("small", {}, `${d.motivoAnulacion} · anuló ${d.anuladaPor} · autorizó ${d.anulacionAutorizadaPor}`))) : null;
  const acciones = [{ texto: "Cerrar" }];
  if (ses.tiene("ReimprimirFacturas")) acciones.push({ texto: "Reimprimir (copia)", accion: () => imprimirFactura(id, true).then(() => cargar()) });
  if (d.entrega && ses.tiene("ReimprimirFacturas")) acciones.push({ texto: "Hoja de entrega", accion: () => imprimirHojaEntrega(id) });
  if (!r.anulada && ses.tiene("AnularFacturas")) acciones.push({ texto: "Anular", clase: "btn-peligro", accion: () => anular(r) });
  dialogo({ titulo: `Factura ${String(r.id).padStart(5, "0")}`, subtitulo: `${formato.fechaHora(r.fecha)} · ${r.titulo} · cobró ${r.cobradoPor || r.empleado}`,
    clase: "lateral-dlg", contenido: [anulacion, lineas(d), r.reimpresiones ? h("p", { class: "nota-campo" }, `Reimpresa ${r.reimpresiones} vez/veces (cada copia queda en la bitácora).`) : null], acciones });
}

async function anular(r) {
  const motivo = await pedirTexto({ titulo: `Anular factura ${String(r.id).padStart(5, "0")}`, subtitulo: `${cordobas(r.total)}. No se borra: queda marcada como ANULADA con tu nombre y deja de contar en las ventas y en el cierre.`,
    etiqueta: "Motivo de la anulación", minimo: 10, boton: "Anular factura" });
  if (!motivo) return;
  await api.post(`/api/facturas/${r.id}/anular`, { motivo });
  avisar("Factura anulada.", "exito");
  await cargar();
}

export async function montar(seccion, sesion) {
  ses = sesion;
  totales = h("div", { class: "cifras" });
  resultado = h("div");
  filtros = controles();
  poner(seccion, h("div", { class: "pagina" },
    cabeceraPagina("Facturas", soloVer() ? "Buscá una factura para verla o reimprimirla." : "Buscá cualquier factura. Ninguna se borra: las anuladas quedan visibles con su motivo."),
    filtros, soloVer() ? null : totales, tarjeta(null, resultado)));
  alServidor(seccion, ["caja"], cargar);
}

export async function mostrar() {
  await cargar();
}
