// vistas/envivo.js — En vivo (gerente): lo que está pasando ahora mismo. Cuentas abiertas, lo vendido hoy
// y las últimas facturas; se actualiza solo con cada venta.
"use strict";
import { h, poner, cordobas, formato, duracion } from "../dom.js";
import { api } from "../api.js";
import { cabeceraPagina, tarjeta, tabla, cargando, vacio, alServidor } from "../ui.js";
import { pastel } from "../graficos.js";
import { cifra } from "./comun.js";

let cuerpo = null;

function cuentas(lista) {
  if (!lista.length) return vacio("No hay cuentas abiertas ahora.", "mesas");
  return h("div", { class: "cuentas-vivo" }, lista.map((p) => h("article", { class: "cuenta-vivo" + (p.minutosAbierto >= 60 ? " tarde" : "") },
    h("div", {}, h("strong", {}, p.titulo), h("small", {}, [p.nombreCliente, p.nombreEmpleado].filter(Boolean).join(" · "))),
    h("div", { class: "der" }, h("b", {}, cordobas(p.total)), h("small", {}, `${duracion(p.minutosAbierto)} · ${p.items.reduce((a, i) => a + i.cantidad, 0)} platos`)),
    p.estadoCocina === "EnCocina" ? h("span", { class: "etiqueta ambar" }, "En cocina") : p.estadoCocina === "Listo" ? h("span", { class: "etiqueta verde" }, "Listo") : null)));
}

function pintar(inicio, abiertas, facturas) {
  const hoy = inicio.kpis.find((k) => k.clave === "hoy");
  const porCobrar = abiertas.reduce((a, p) => a + p.total, 0);
  poner(cuerpo,
    h("div", { class: "kpis cuatro" },
      cifra("Vendido hoy", cordobas(hoy.valor), `${facturas.filter((f) => !f.anulada).length} facturas`, { destacado: true, nombreIcono: "grafico" }),
      cifra("Cuentas abiertas", formato.numero(abiertas.length), `${cordobas(porCobrar)} por cobrar`, { nombreIcono: "mesas" }),
      cifra("Efectivo hoy", cordobas(inicio.efectivoHoy), "cobrado en efectivo", { nombreIcono: "efectivo" }),
      cifra("Fiados", cordobas(inicio.fiadoPendiente), `${inicio.fiados} sin pagar`, { nombreIcono: "reloj", tono: inicio.fiados ? "atencion" : "" })),
    h("div", { class: "rejilla principal" },
      tarjeta("Cuentas abiertas ahora", cuentas(abiertas)),
      tarjeta("Cómo pagaron hoy", inicio.metodosPago.length ? pastel(inicio.metodosPago, { titulo: "Formas de pago de hoy" }) : vacio("Sin cobros hoy."))),
    tarjeta("Últimas facturas de hoy", tabla([
      { titulo: "Hora", valor: (f) => formato.hora(f.fecha) },
      { titulo: "N.º", valor: (f) => String(f.id).padStart(5, "0") },
      { titulo: "Orden", valor: (f) => f.titulo + (f.cliente ? " · " + f.cliente : "") },
      { titulo: "Pago", valor: (f) => (f.anulada ? "Anulada" : f.metodo), clase: "ocultar-movil" },
      { titulo: "Total", valor: (f) => cordobas(f.total), clase: "der fuerte" },
    ], facturas.slice(0, 15), { claseFila: (f) => (f.anulada ? "anulada" : ""), vacio: "Todavía no hay facturas hoy." })));
}

async function cargar() {
  try {
    const [inicio, abiertas, facturas] = await Promise.all([api.get("/api/inicio"), api.get("/api/panel/pedidos"), api.get("/api/facturas/hoy")]);
    pintar(inicio, abiertas.filter((p) => p.items.length), facturas);
  } catch (e) {
    poner(cuerpo, vacio(e.message, "escudo"));
  }
}

export async function montar(seccion) {
  cuerpo = h("div", { class: "pila" }, cargando());
  poner(seccion, h("div", { class: "pagina" },
    cabeceraPagina("En vivo", "Lo que está pasando ahora en el restaurante. Se actualiza solo.", h("span", { class: "vivo" }, h("i"), "En vivo")), cuerpo));
  alServidor(seccion, ["pedidos", "caja", "cocina"], cargar);
}

export async function mostrar() {
  await cargar();
}
