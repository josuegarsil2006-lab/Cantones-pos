// vistas/inicio.js — Inicio del administrador y del gerente (como el sistema anterior, más claro):
// lo vendido hoy, facturas, efectivo, fiados, ventas por hora, pastel de pagos, lo más vendido y accesos rápidos.
"use strict";
import { h, poner, cordobas, formato } from "../dom.js";
import { api } from "../api.js";
import { tarjeta, cargando, vacio, alServidor, boton } from "../ui.js";
import { barrasPico, barras, pastel } from "../graficos.js";
import { cifra, accesos } from "./comun.js";

const ACCESOS = [
  { vista: "fiados", icono: "reloj", titulo: "Fiados", texto: "Facturas pendientes de pago", permiso: "CobrarFiados" },
  { vista: "facturas", icono: "facturas", titulo: "Facturas", texto: "Historial, reimprimir y anular", permiso: "VerVentas" },
  { vista: "clientes", icono: "usuarios", titulo: "Clientes", texto: "Clientes de delivery", permiso: "GestionarClientes" },
  { vista: "reportes", icono: "grafico", titulo: "Reportes", texto: "Barras, pastel y comparaciones", permiso: "VerEstadisticas" },
  { vista: "mandados", icono: "alerta", titulo: "Morosos", texto: "Quién le debe al negocio", permiso: "Mandados" },
  { vista: "bitacora", icono: "cuenta", titulo: "Bitácora", texto: "Quién hizo cada cosa", permiso: "VerBitacora" },
  { vista: "mandadococina", icono: "lista", titulo: "Mandado a cocina", texto: "Platos enviados y su total", permiso: "PantallaCocina" },
  { vista: "gastos", icono: "dolar", titulo: "Gastos", texto: "Anotar gas, luz u otros pagos", permiso: "Gastos" },
  { vista: "cierre", icono: "efectivo", titulo: "Cierre de caja", texto: "Contar el dinero y cuadrar", permiso: "CerrarCaja" },
  { vista: "productos", icono: "cuadros", titulo: "Productos", texto: "Menú, precios y fotos", permiso: "ModificarProductos" },
  { vista: "usuarios", icono: "escudo", titulo: "Usuarios", texto: "Cajeros, gerentes y permisos", permiso: "GestionarUsuarios" },
  { vista: "red", icono: "imprimir", titulo: "Red e impresora", texto: "Impresoras, respaldo y nube", permiso: "ConfigurarSistema" },
];

let sesion = null;
let cuerpo = null;
let saludo = null;

function kpi(d, clave) {
  return d.kpis.find((k) => k.clave === clave) || { valor: 0, anterior: null, detalle: "" };
}

function cifras(d) {
  const hoy = kpi(d, "hoy");
  const ticket = kpi(d, "ticket");
  const comparacion = hoy.anterior !== null ? `Ayer: ${cordobas(hoy.anterior)}` : "";
  return h("div", { class: "kpis cuatro" },
    cifra("Vendido hoy", cordobas(hoy.valor), comparacion, { destacado: true, nombreIcono: "grafico" }),
    cifra("Facturas hoy", formato.numero(kpi(d, "clientes").valor), `Ticket promedio ${cordobas(ticket.valor)}`, { nombreIcono: "facturas" }),
    cifra("Cobrado en efectivo", cordobas(d.efectivoHoy), "Sin contar fondo ni gastos", { nombreIcono: "efectivo" }),
    cifra("Fiados por cobrar", cordobas(d.fiadoPendiente), d.fiados ? `${d.fiados} facturas sin pagar` : "Nadie debe", { nombreIcono: "reloj", tono: d.fiados ? "atencion" : "" }));
}

function ranking(lista) {
  if (!lista.length) return vacio("Todavía no hay ventas hoy.", "ventas");
  const max = Math.max(...lista.map((p) => p.monto), 1);
  return h("ol", { class: "ranking" }, lista.map((p, i) => h("li", {},
    h("span", { class: "puesto" }, String(i + 1)),
    h("span", { class: "nombre" }, h("strong", {}, p.nombre), h("small", {}, p.cantidad === 1 ? "1 vendido" : `${p.cantidad} vendidos`)),
    h("meter", { min: 0, max, value: p.monto, "aria-label": `${p.nombre}: ${cordobas(p.monto)}` }),
    h("b", {}, cordobas(p.monto)))));
}

function alertas(lista) {
  if (!lista.length) return vacio("Todo en orden.", "escudo");
  return h("div", { class: "alertas" }, lista.map((a) => h("div", { class: "alerta " + a.nivel }, h("i"),
    h("div", {}, h("strong", {}, a.titulo), h("small", {}, a.detalle)))));
}

function pintar(d) {
  const permitidos = ACCESOS.filter((a) => sesion.tiene(a.permiso));
  poner(cuerpo,
    cifras(d),
    h("div", { class: "rejilla principal" },
      tarjeta("Ventas de hoy por hora", barrasPico(d.ventasPorHora, { titulo: "Ventas de hoy por hora" })),
      tarjeta("Cómo pagaron hoy", d.metodosPago.length ? pastel(d.metodosPago, { titulo: "Formas de pago de hoy" }) : vacio("Sin cobros hoy."))),
    h("div", { class: "rejilla principal" },
      tarjeta("Lo más vendido hoy", ranking(d.masVendidos)),
      tarjeta("Tipo de venta hoy", d.tiposOrden.length ? pastel(d.tiposOrden, { titulo: "Tipo de venta de hoy" }) : vacio("Sin cobros hoy."))),
    h("div", { class: "rejilla dos" },
      tarjeta("Últimos 7 días", barras(d.ultimos7Dias, { comparacion: true, titulo: "Ventas de los últimos 7 días" }),
        h("div", { class: "leyenda-grafico" }, h("span", {}, h("i", { class: "c1" }), "Esta semana"), h("span", {}, h("i", { class: "c5" }), "Semana anterior"))),
      tarjeta("Para tener en cuenta", d.resumen.length ? h("ul", { class: "resumen-negocio" }, d.resumen.map((r) => h("li", {}, r))) : null, alertas(d.alertas))),
    permitidos.length ? h("section", { class: "bloque-accesos" }, h("h2", {}, "Accesos rápidos"), accesos(permitidos)) : null);
}

async function cargar() {
  try {
    pintar(await api.get("/api/inicio"));
  } catch (e) {
    poner(cuerpo, vacio(e.message, "escudo"));
  }
}

function cabecera() {
  const fecha = new Intl.DateTimeFormat("es-NI", { weekday: "long", day: "numeric", month: "long", year: "numeric" }).format(new Date());
  const nombre = sesion.perfil.nombreCompleto.split(" ").slice(0, 2).join(" ");
  saludo = h("div", { class: "pagina-cab" }, h("div", {}, h("h1", {}, `Hola, ${nombre}`), h("p", { class: "fecha-larga" }, fecha)),
    h("div", { class: "acciones" }, h("span", { class: "vivo" }, h("i"), "En vivo")));
  return saludo;
}

export async function montar(seccion, s) {
  sesion = s;
  cuerpo = h("div", { class: "pila" }, cargando());
  poner(seccion, h("div", { class: "pagina" }, cabecera(), cuerpo));
  alServidor(seccion, ["pedidos", "caja"], cargar);
}

export async function mostrar() {
  await cargar();
}
