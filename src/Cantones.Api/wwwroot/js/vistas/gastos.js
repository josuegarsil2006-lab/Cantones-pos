// vistas/gastos.js — Gastos pagados con dinero de la caja (gas, hielo, luz…). Se restan en el cierre de caja.
"use strict";
import { h, poner, cordobas, formato, avisar } from "../dom.js";
import { api } from "../api.js";
import { cabeceraPagina, tarjeta, tabla, cargando, vacio, alServidor, boton, confirmar, campo, entrada } from "../ui.js";
import { rangoFechas, cifra } from "./comun.js";

const SUGERENCIAS = ["Gas", "Hielo", "Luz", "Agua", "Verduras", "Pollo", "Bolsas y desechables", "Transporte", "Pago a ayudante"];
let cuerpo = null;
let rango = null;
let concepto = null;
let monto = null;

async function registrar() {
  await api.post("/api/gastos", { concepto: concepto.value.trim(), monto: Number(monto.value) });
  avisar("Gasto anotado. Se resta en el cierre de caja.", "exito");
  concepto.value = "";
  monto.value = "";
  concepto.focus();
  await cargar();
}

async function borrar(g) {
  if (!(await confirmar("Eliminar gasto", `${g.concepto}: ${cordobas(g.monto)}. Queda anotado en la bitácora.`, "Eliminar"))) return;
  await api.borrar("/api/gastos/" + g.id);
  avisar("Gasto eliminado.", "exito");
  await cargar();
}

function formulario() {
  concepto = entrada({ maxlength: 200, placeholder: "¿En qué se gastó?", list: "sugerencias-gasto" });
  monto = entrada({ type: "number", min: 0, step: "any", inputmode: "decimal", placeholder: "0.00" });
  const lista = h("datalist", { id: "sugerencias-gasto" }, SUGERENCIAS.map((s) => h("option", { value: s })));
  const form = h("form", { class: "form-gasto" }, campo("Concepto", concepto), campo("Monto (C$)", monto),
    h("button", { type: "submit", class: "btn btn-miel" }, "Anotar gasto"), lista);
  form.addEventListener("submit", async (ev) => {
    ev.preventDefault();
    try { await registrar(); } catch (e) { avisar(e.message, "error"); }
  });
  return form;
}

function pintar(lista) {
  const total = lista.reduce((a, g) => a + g.monto, 0);
  const porConcepto = Object.entries(lista.reduce((a, g) => ({ ...a, [g.concepto]: (a[g.concepto] || 0) + g.monto }), {}))
    .sort((a, b) => b[1] - a[1]);
  poner(cuerpo,
    h("div", { class: "kpis tres" },
      cifra("Total de gastos", cordobas(total), "en el período", { destacado: true, nombreIcono: "dolar" }),
      cifra("Gastos anotados", formato.numero(lista.length), "", { nombreIcono: "lista" }),
      cifra("El más grande", porConcepto.length ? cordobas(porConcepto[0][1]) : cordobas(0), porConcepto.length ? porConcepto[0][0] : "—", { nombreIcono: "grafico" })),
    tarjeta("Gastos del período", tabla([
      { titulo: "Fecha", valor: (g) => formato.fechaHora(g.fecha) },
      { titulo: "Concepto", valor: (g) => h("strong", {}, g.concepto) },
      { titulo: "Anotó", valor: (g) => g.usuario, clase: "ocultar-movil" },
      { titulo: "Monto", valor: (g) => cordobas(g.monto), clase: "der fuerte" },
      { titulo: "", valor: (g) => boton("Eliminar", "btn-texto peligro", () => borrar(g), "basura"), clase: "der" },
    ], lista, { vacio: "No hay gastos en este período." })));
}

async function cargar() {
  const { desde, hasta } = rango.valor();
  try {
    pintar(await api.get("/api/gastos", { desde, hasta }));
  } catch (e) {
    poner(cuerpo, vacio(e.message, "escudo"));
  }
}

export async function montar(seccion) {
  rango = rangoFechas(cargar, { inicial: "hoy", atajos: ["hoy", "ayer", "semana", "mes", "anterior"] });
  cuerpo = h("div", { class: "pila" }, cargando());
  poner(seccion, h("div", { class: "pagina" },
    cabeceraPagina("Gastos", "Anotá lo que se paga con dinero de la caja. En el cierre se resta del efectivo."),
    h("div", { class: "rejilla dos" }, tarjeta("Anotar un gasto", formulario()), tarjeta("Período", rango.nodo)), cuerpo));
  alServidor(seccion, ["caja"], cargar);
}

export async function mostrar() {
  await cargar();
}
