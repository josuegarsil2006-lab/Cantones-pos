// vistas/cierre.js — Cierre de caja como el sistema anterior, paso a paso y sin turnos:
// 1) período y fondo, 2) lo que dice el sistema, 3) contar billetes, 4) guardar e imprimir el reporte.
"use strict";
import { h, poner, cordobas, formato, avisar } from "../dom.js";
import { api } from "../api.js";
import { cabeceraPagina, tarjeta, tabla, cargando, vacio, boton, campo, entrada } from "../ui.js";
import { imprimirDocumento } from "../imprimir.js";
import { cifra } from "./comun.js";

let cuerpo = null;
let historial = null;
let datos = null;
const control = {};
const conteo = { cordobas: {}, dolares: {} };

function local(texto) {
  return String(texto).slice(0, 16);
}

function ahoraLocal() {
  const d = new Date();
  d.setMinutes(d.getMinutes() - d.getTimezoneOffset());
  return d.toISOString().slice(0, 16);
}

function periodo() {
  control.desde = entrada({ type: "datetime-local" });
  control.hasta = entrada({ type: "datetime-local" });
  control.fondo = entrada({ type: "number", min: 0, step: "any", inputmode: "decimal" });
  const atajos = h("div", { class: "chips" },
    h("button", { type: "button", class: "chip", dataset: { a: "dia" } }, "Día completo de hoy"),
    h("button", { type: "button", class: "chip", dataset: { a: "ultimo" } }, "Desde el último cierre"),
    h("button", { type: "button", class: "chip", dataset: { a: "ahora" } }, "Hasta ahora"));
  atajos.addEventListener("click", (ev) => {
    const a = ev.target.closest("[data-a]")?.dataset.a;
    if (a === "dia") { control.desde.value = formato.hoyIso() + "T00:00"; control.hasta.value = ahoraLocal(); }
    if (a === "ultimo") { control.desde.value = ""; control.hasta.value = ""; }
    if (a === "ahora") control.hasta.value = ahoraLocal();
    if (a) cargar();
  });
  for (const c of [control.desde, control.hasta, control.fondo]) c.addEventListener("change", cargar);
  return tarjeta("1. Período y fondo inicial", atajos, h("div", { class: "formulario tres" },
    campo("Desde", control.desde), campo("Hasta", control.hasta), campo("Fondo inicial (C$)", control.fondo, "Lo que había en la gaveta al empezar.")));
}

function resumen(n) {
  return tarjeta("2. Lo que dice el sistema",
    h("div", { class: "kpis tres compactas" },
      cifra("Vendido", cordobas(n.totalVendido), `${n.facturas} facturas`, { destacado: true, nombreIcono: "grafico" }),
      cifra("Efectivo córdobas", cordobas(n.efectivoCordobas), "recibido menos vuelto", { nombreIcono: "efectivo" }),
      cifra("Dólares", formato.dolares(n.efectivoDolares), `a C$ ${n.tipoCambio}`, { nombreIcono: "dolar" }),
      cifra("Transferencias", cordobas(n.transferencias), "no están en la gaveta", { nombreIcono: "banco" }),
      cifra("Tarjeta", cordobas(n.tarjetas), "no está en la gaveta", { nombreIcono: "tarjeta" }),
      cifra("Gastos", cordobas(n.gastos), "salieron de la gaveta", { nombreIcono: "basura" }),
      cifra("Abonos de morosos", cordobas(n.abonosMandados), "entraron a la gaveta", { nombreIcono: "alerta" }),
      cifra("Fiado sin cobrar", cordobas(n.pendientes), "no entró dinero", { nombreIcono: "reloj", tono: n.pendientes ? "atencion" : "" }),
      cifra("Anuladas", cordobas(n.montoAnulado), `${n.anuladas} facturas (no cuentan)`, { nombreIcono: "facturas" })),
    h("div", { class: "debe-haber" }, h("span", {}, "En la gaveta debe haber"),
      h("strong", {}, cordobas(n.esperadoCordobas)), n.esperadoDolares ? h("strong", {}, "+ " + formato.dolares(n.esperadoDolares)) : null,
      h("small", {}, `Fondo ${cordobas(n.fondoInicial)} + efectivo ${cordobas(n.efectivoCordobas)} + abonos ${cordobas(n.abonosMandados)} − gastos ${cordobas(n.gastos)}`)));
}

function grilla(denominaciones, clave, simbolo, alCambiar) {
  return h("div", { class: "denominaciones" }, denominaciones.map((d) => {
    const i = entrada({ type: "number", min: 0, step: 1, inputmode: "numeric", "aria-label": `Cantidad de ${simbolo}${d}` }, conteo[clave][d] || "");
    const sub = h("span", {}, "—");
    i.addEventListener("input", () => {
      conteo[clave][d] = Math.max(0, Math.floor(Number(i.value) || 0));
      sub.textContent = conteo[clave][d] ? simbolo + formato.numero(conteo[clave][d] * d) : "—";
      alCambiar();
    });
    return h("label", { class: "denominacion" }, h("b", {}, simbolo + formato.numero(d)), i, sub);
  }));
}

function total(clave) {
  return Object.entries(conteo[clave]).reduce((a, [d, c]) => a + Number(d) * c, 0);
}

function contar(n) {
  const resultado = h("div", { class: "resultado-conteo", "aria-live": "polite" });
  const pintar = () => {
    const c = total("cordobas");
    const u = total("dolares");
    const dif = Math.round(((c - n.esperadoCordobas) + (u - n.esperadoDolares) * n.tipoCambio) * 100) / 100;
    resultado.className = "resultado-conteo " + (dif === 0 ? "ok" : dif > 0 ? "sobra" : "falta");
    poner(resultado, h("span", {}, `Contaste ${cordobas(c)}${u ? " + " + formato.dolares(u) : ""}`),
      h("strong", {}, dif === 0 ? "¡Cuadra exacto!" : dif > 0 ? `Sobran ${cordobas(dif)}` : `Faltan ${cordobas(-dif)}`));
  };
  pintar();
  return tarjeta("3. Contá el dinero de la gaveta",
    h("div", { class: "rejilla dos" },
      h("div", {}, h("h3", {}, "Córdobas"), grilla(datos.billetes, "cordobas", "C$", pintar)),
      h("div", {}, h("h3", {}, "Dólares"), grilla(datos.billetesDolar, "dolares", "$", pintar))), resultado);
}

function guardar() {
  const nota = h("textarea", { class: "entrada", rows: 2, maxlength: 500, placeholder: "Opcional: por qué sobra o falta, quién entrega la caja…" });
  return tarjeta("4. Guardar el cierre", campo("Nota", nota),
    h("div", { class: "acciones-fila" }, boton("Guardar cierre e imprimir", "btn-miel btn-grande", async () => {
      const cmd = { desde: datos.desde, hasta: datos.hasta, fondoInicial: Number(control.fondo.value || 0),
        conteoCordobas: Object.fromEntries(Object.entries(conteo.cordobas).filter(([, c]) => c > 0)),
        conteoDolares: Object.fromEntries(Object.entries(conteo.dolares).filter(([, c]) => c > 0)), nota: nota.value.trim() || null };
      const c = await api.post("/api/cierre", cmd);
      avisar(c.diferencia === 0 ? "Cierre guardado. ¡Cuadró exacto!" : `Cierre guardado. Diferencia: ${cordobas(c.diferencia)}`, "exito");
      await imprimirDocumento(documentoCierre(c));
      conteo.cordobas = {};
      conteo.dolares = {};
      await cargar();
    }, "check")));
}

/** Reporte del cierre en papel de 80 mm. */
function documentoCierre(c) {
  const l = (texto, derecha = null, puntos = 8.5, centrado = false) => ({ texto, derecha, puntos, centrado, esSeparador: false, negrita: true });
  const sep = { texto: "", derecha: null, puntos: 8, centrado: false, esSeparador: true, negrita: true };
  return { tipo: "factura", titulo: "Cierre de caja", lineas: [
    l("CIERRE DE CAJA", null, 11, true), l(`${formato.fechaHora(c.desde)} a ${formato.fechaHora(c.hasta)}`, null, 8, true), l("Cerró: " + c.usuario, null, 8, true), sep,
    l("Vendido", cordobas(c.totalVendido)), l("Facturas", String(c.facturas)), l("Transferencias", cordobas(c.transferencias)), l("Tarjeta", cordobas(c.tarjetas)),
    l("Fiado sin cobrar", cordobas(c.pendientes)), sep,
    l("Fondo inicial", cordobas(c.fondoInicial)), l("Efectivo C$", cordobas(c.efectivoCordobas)), l("Abonos morosos", cordobas(c.abonosMandados)),
    l("Gastos", "-" + cordobas(c.gastos)), l("Debe haber C$", cordobas(c.esperadoCordobas), 9.5), l("Debe haber US$", formato.dolares(c.esperadoDolares)), sep,
    l("Contado C$", cordobas(c.contadoCordobas), 9.5), l("Contado US$", formato.dolares(c.contadoDolares)),
    l(c.diferencia === 0 ? "CUADRA" : c.diferencia > 0 ? "SOBRAN" : "FALTAN", cordobas(Math.abs(c.diferencia)), 12), c.nota ? l("Nota: " + c.nota, null, 8) : null,
  ].filter(Boolean) };
}

async function cargarHistorial() {
  const lista = await api.get("/api/cierre/historial");
  poner(historial, tabla([
    { titulo: "Cerrado", valor: (c) => formato.fechaHora(c.fecha) },
    { titulo: "Período", valor: (c) => `${formato.fechaHora(c.desde)} → ${formato.hora(c.hasta)}`, clase: "ocultar-movil" },
    { titulo: "Cerró", valor: (c) => c.usuario, clase: "ocultar-movil" },
    { titulo: "Vendido", valor: (c) => cordobas(c.totalVendido), clase: "der" },
    { titulo: "Diferencia", valor: (c) => h("span", { class: "etiqueta " + (c.diferencia === 0 ? "verde" : c.diferencia > 0 ? "azul" : "rojo") },
      c.diferencia === 0 ? "Cuadró" : (c.diferencia > 0 ? "Sobró " : "Faltó ") + cordobas(Math.abs(c.diferencia))), clase: "der" },
  ], lista, { alClic: (c) => imprimirDocumento(documentoCierre(c)), vacio: "Todavía no hay cierres guardados." }));
}

async function cargar() {
  poner(cuerpo, cargando());
  try {
    datos = await api.get("/api/cierre", { desde: control.desde.value, hasta: control.hasta.value, fondo: control.fondo.value });
    control.desde.value = local(datos.desde);
    control.hasta.value = local(datos.hasta);
    control.fondo.value = datos.numeros.fondoInicial;
    poner(cuerpo, resumen(datos.numeros), contar(datos.numeros), guardar());
    await cargarHistorial();
  } catch (e) {
    poner(cuerpo, vacio(e.message, "escudo"));
  }
}

export async function montar(seccion) {
  cuerpo = h("div", { class: "pila" }, cargando());
  historial = h("div");
  poner(seccion, h("div", { class: "pagina" },
    cabeceraPagina("Cierre de caja", "Podés cerrar el día completo o solo un turno por horas. La otra computadora puede seguir vendiendo."),
    periodo(), cuerpo, tarjeta("Cierres anteriores (tocá uno para reimprimirlo)", historial)));
}

export async function mostrar() {
  await cargar();
}
