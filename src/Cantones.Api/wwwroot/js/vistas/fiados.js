// vistas/fiados.js — Facturas que salieron "pendientes de pago": quién debe, desde cuándo y cobrarlas.
"use strict";
import { h, poner, cordobas, formato, avisar } from "../dom.js";
import { api } from "../api.js";
import { cabeceraPagina, tarjeta, tabla, cargando, vacio, alServidor, boton } from "../ui.js";
import { pedirPago } from "../pagar.js";
import { imprimirFactura } from "../imprimir.js";
import { cifra, pasarPuertaDeGerencia } from "./comun.js";

let ses = null;
let cuerpo = null;
let buscar = null;
let lista = [];

function dias(fecha) {
  const d = Math.floor((Date.now() - new Date(fecha).getTime()) / 86400000);
  return d <= 0 ? "Hoy" : d === 1 ? "Ayer" : `Hace ${d} días`;
}

async function cobrar(f) {
  const negocio = await api.get("/api/negocio");
  const pagos = await pedirPago({ titulo: `Cobrar fiado de ${f.cliente || "cliente"}`, subtitulo: `Factura ${String(f.id).padStart(5, "0")} · ${formato.fechaHora(f.fecha)}`,
    total: f.total, negocio });
  if (!pagos) return;
  const r = await api.post(`/api/fiados/${f.id}/cobrar`, { pagos });
  avisar(r.cambio > 0 ? `Cobrado. Vuelto: ${cordobas(r.cambio)}` : "Cobrado. Ya no debe esa factura.", "exito");
  await cargar();
}

function pintar() {
  const t = (buscar.value || "").trim().toLowerCase();
  const filtrados = t ? lista.filter((f) => (f.cliente || "").toLowerCase().includes(t) || String(f.id).includes(t)) : lista;
  const total = lista.reduce((a, f) => a + f.total, 0);
  const personas = new Set(lista.map((f) => (f.cliente || "").trim().toLowerCase())).size;
  poner(cuerpo,
    h("div", { class: "kpis tres" },
      cifra("Total fiado", cordobas(total), "Todo lo que falta cobrar", { destacado: true, nombreIcono: "reloj" }),
      cifra("Facturas", formato.numero(lista.length), "pendientes de pago", { nombreIcono: "facturas" }),
      cifra("Personas", formato.numero(personas), "que deben", { nombreIcono: "usuarios" })),
    tarjeta(null, tabla([
      { titulo: "Factura", valor: (f) => String(f.id).padStart(5, "0"), clase: "fuerte" },
      { titulo: "Quién debe", valor: (f) => h("span", {}, h("strong", {}, f.cliente || "—"), h("small", { class: "bloque" }, f.titulo)) },
      { titulo: "Fecha", valor: (f) => h("span", {}, formato.fechaHora(f.fecha), h("small", { class: "bloque" }, dias(f.fecha))), clase: "ocultar-movil" },
      { titulo: "Atendió", valor: (f) => f.empleado, clase: "ocultar-movil" },
      { titulo: "Debe", valor: (f) => cordobas(f.total), clase: "der fuerte" },
      { titulo: "", valor: (f) => h("span", { class: "botones-fila" },
        boton("Imprimir", "btn-borde btn-chico", () => imprimirFactura(f.id, true), "imprimir"),
        boton("Cobrar", "btn-miel btn-chico", () => cobrar(f), "efectivo")), clase: "der" },
    ], filtrados, { vacio: t ? "Nadie con ese nombre debe." : "¡Nadie debe! No hay facturas pendientes de pago." })));
}

async function cargar() {
  try {
    lista = await api.get("/api/fiados");
    pintar();
  } catch (e) {
    poner(cuerpo, vacio(e.message, "escudo"));
  }
}

export async function montar(seccion, sesion) {
  ses = sesion;
  buscar = h("input", { type: "search", class: "entrada", placeholder: "Buscar por nombre o número…", "aria-label": "Buscar fiado" });
  buscar.addEventListener("input", pintar);
  cuerpo = h("div", { class: "pila" }, cargando());
  poner(seccion, h("div", { class: "pagina" },
    cabeceraPagina("Fiados", "Facturas que salieron pendientes de pago. Cuando la persona pague, tocá Cobrar.", buscar), cuerpo));
  alServidor(seccion, ["caja", "pedidos"], cargar);
}

export async function mostrar() {
  if (!(await pasarPuertaDeGerencia(ses))) {
    avisar("Se necesita el PIN de gerencia para abrir esta sección.", "error");
    document.dispatchEvent(new CustomEvent("ir-a", { detail: "ventas" }));
    return;
  }
  await cargar();
}
