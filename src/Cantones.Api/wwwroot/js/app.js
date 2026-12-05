// app.js — Esqueleto del sistema: perfil y permisos, menú, rutas (#/ventas…), tiempo real y "Mi cuenta".
"use strict";
import { h, poner, icono, avisar } from "./dom.js";
import { api, configurarApi } from "./api.js";
import { dialogo, pedirAutorizacion, campo, entrada, interruptor } from "./ui.js";
import { estado } from "./estado.js";

const $ = (s) => document.querySelector(s);
const VISTAS_CAJA = new Set(["ventas", "cocina"]);
const MODULOS = {
  inicio: () => import("./vistas/inicio.js"), envivo: () => import("./vistas/envivo.js"), fiados: () => import("./vistas/fiados.js"),
  facturas: () => import("./vistas/facturas.js"), mandados: () => import("./vistas/mandados.js"), clientes: () => import("./vistas/clientes.js"),
  reportes: () => import("./vistas/reportes.js"), bitacora: () => import("./vistas/bitacora.js"),
  mandadococina: () => import("./vistas/mandadococina.js"), gastos: () => import("./vistas/gastos.js"), cierre: () => import("./vistas/cierre.js"),
  productos: () => import("./vistas/productos.js"), usuarios: () => import("./vistas/usuarios.js"), red: () => import("./vistas/red.js"),
  ajustes: () => import("./vistas/ajustes.js"),
};
const montadas = new Map();
let cajaLista = null;
const alertas = [];

export const sesion = { perfil: null, tiene: (p) => sesion.perfil?.permisos.includes(p) ?? false };

/** Avisos del servidor en tiempo real: las pantallas escuchan "servidor" y se actualizan solas. */
function conectarEventos() {
  const fuente = new EventSource("/api/eventos");
  for (const tema of ["pedidos", "cocina", "caja", "listo", "alerta", "mandados", "menu"]) {
    fuente.addEventListener(tema, (ev) => {
      let datos = {};
      try { datos = JSON.parse(ev.data); } catch { /* sin datos */ }
      document.dispatchEvent(new CustomEvent("servidor", { detail: { tema, datos } }));
    });
  }
  fuente.addEventListener("hola", () => marcarLinea(true));
  fuente.onerror = () => marcarLinea(false);
}

function marcarLinea(enLinea) {
  const el = $("#estado-linea");
  el.classList.toggle("caido", !enLinea);
  el.lastElementChild.textContent = enLinea ? "En línea · tiempo real" : "Reconectando…";
}

function ponerIconos(raiz = document) {
  for (const el of raiz.querySelectorAll("[data-icono]")) el.replaceWith(icono(el.dataset.icono));
}

function vistaPermitida(boton) {
  return boton.dataset.permisos.split(",").some((p) => sesion.tiene(p));
}

function prepararMenu() {
  const botones = [...document.querySelectorAll("#nav [data-vista]")];
  let primarias = 0;
  for (const b of botones) {
    b.hidden = !vistaPermitida(b);
    if (!b.hidden && primarias++ >= 4) b.classList.add("solo-escritorio");
  }
  for (const g of document.querySelectorAll("#nav [data-grupo]")) {
    let sig = g.nextElementSibling;
    let alguno = false;
    while (sig && !sig.hasAttribute("data-grupo")) { if (sig.dataset.vista && !sig.hidden) alguno = true; sig = sig.nextElementSibling; }
    g.hidden = !alguno;
  }
  $("#btn-mas").hidden = primarias <= 5;
}

function vistaInicial() {
  const pedida = location.hash.replace("#/", "");
  const permitidas = [...document.querySelectorAll("#nav [data-vista]")].filter((b) => !b.hidden).map((b) => b.dataset.vista);
  if (permitidas.includes(pedida)) return pedida;
  return permitidas.includes(sesion.perfil.pantallaInicial) ? sesion.perfil.pantallaInicial : permitidas[0];
}

async function irA(vista) {
  const boton = document.querySelector(`#nav [data-vista="${vista}"]`);
  if (!boton || boton.hidden) return;
  estado.vista = vista;
  configurarApi({ modulo: vista });
  if (location.hash !== "#/" + vista) history.replaceState(null, "", "#/" + vista);
  for (const b of document.querySelectorAll("#nav [data-vista]")) b.toggleAttribute("aria-current", b.dataset.vista === vista);
  for (const b of document.querySelectorAll("#nav [aria-current]")) b.setAttribute("aria-current", "page");
  for (const s of document.querySelectorAll("#vista > section")) s.hidden = s.id !== "v-" + vista;
  $("#cuenta")?.classList.remove("abierta");
  document.dispatchEvent(new CustomEvent("vista-oculta"));
  try {
    if (VISTAS_CAJA.has(vista)) await mostrarCaja(vista);
    else await mostrarModulo(vista);
  } catch (e) {
    avisar(e.message, "error");
  }
}

async function mostrarCaja(vista) {
  cajaLista ??= import("./caja-vistas.js").then(async (m) => { await m.iniciarCaja(sesion); return m; });
  const m = await cajaLista;
  await m.mostrar(vista);
}

async function mostrarModulo(vista) {
  const seccion = $("#v-" + vista);
  if (!montadas.has(vista)) {
    const m = await MODULOS[vista]();
    montadas.set(vista, m);
    await m.montar(seccion, sesion);
    ponerIconos(seccion);
  }
  await montadas.get(vista).mostrar?.();
}

function pintarUsuario(p) {
  const roles = { Cajero: "Cajero", Gerente: "Gerente", Administrador: "Administrador" };
  $("#nombre-usuario").textContent = p.nombreCompleto;
  $("#rol-usuario").textContent = p.cargo || roles[p.rol] || p.rol;
  $("#avatar").textContent = p.nombreCompleto.trim().charAt(0).toUpperCase() || "·";
}

function aplicarTema(tema, letra) {
  const oscuro = tema === "oscuro";
  let local = null;
  try { local = localStorage.getItem("cantones.tema"); } catch { /* sin almacenamiento */ }
  document.documentElement.dataset.tema = local || (oscuro ? "oscuro" : "claro");
  document.documentElement.dataset.letra = letra || "normal";
}

/** Contadores del menú: cuántos fiados hay y cuántas personas deben (morosos), como en el sistema anterior. */
async function refrescarContadores() {
  if (sesion.tiene("CobrarFiados")) {
    const fiados = await api.get("/api/fiados").catch(() => null);
    if (fiados) {
      const el = $("#cnt-fiados");
      el.textContent = String(fiados.length);
      el.hidden = !fiados.length;
    }
  }
  if (sesion.tiene("Mandados")) {
    const m = await api.get("/api/mandados").catch(() => null);
    if (m) $("#txt-morosos").textContent = m.personas === 1 ? "1 moroso" : `${m.personas} morosos`;
  }
}

function registrarAlerta(datos) {
  alertas.unshift({ ...datos, fecha: new Date() });
  alertas.splice(30);
  const el = $("#cnt-alertas");
  el.textContent = String(Math.min(99, Number(el.textContent || 0) + 1));
  el.hidden = false;
  if (sesion.tiene("VerBitacora")) avisar(`${datos.accion}: ${datos.descripcion}`, "");
}

function verAlertas() {
  $("#cnt-alertas").hidden = true;
  $("#cnt-alertas").textContent = "0";
  const lista = alertas.length
    ? h("div", { class: "alertas" }, alertas.map((a) => h("div", { class: "alerta advertencia" }, h("i"),
      h("div", {}, h("strong", {}, `${a.accion} · ${a.modulo}`), h("small", {}, `${a.descripcion} — ${a.usuario || ""} ${a.fecha.toLocaleTimeString("es-NI")}`)))))
    : h("p", { class: "texto-suave" }, "No hay alertas nuevas desde que abriste el sistema.");
  dialogo({ titulo: "Alertas en tiempo real", subtitulo: "Anulaciones, retiros, descuentos, cambios de permisos y más.", contenido: [lista],
    acciones: sesion.tiene("VerBitacora") ? [{ texto: "Ver bitácora completa", clase: "btn-miel", accion: () => irA("bitacora") }] : [] });
}

function menuMovil() {
  const botones = [...document.querySelectorAll("#nav [data-vista]")].filter((b) => !b.hidden);
  const contenido = h("div", { class: "menu-acciones" }, botones.map((b) => {
    const titulo = [...b.children].filter((n) => n.tagName === "SPAN").map((n) => n.textContent).join("").trim();
    const x = h("button", { type: "button" }, h("strong", {}, titulo));
    x.addEventListener("click", () => { d.close(); irA(b.dataset.vista); });
    return x;
  }));
  const d = dialogo({ titulo: "Menú", contenido: [contenido] });
}

function miCuenta() {
  const actual = entrada({ type: "password", autocomplete: "current-password" });
  const nueva = entrada({ type: "password", autocomplete: "new-password" });
  const pin = entrada({ type: "password", inputmode: "numeric", maxlength: 8, autocomplete: "off" });
  let nombreEquipo = "";
  try { nombreEquipo = localStorage.getItem("cantones.equipo") || ""; } catch { /* nada */ }
  const equipo = entrada({ maxlength: 40, placeholder: "Ej.: Caja principal, Teléfono de María" }, nombreEquipo);
  const oscuro = interruptor("Tema oscuro en este equipo", document.documentElement.dataset.tema === "oscuro");
  dialogo({ titulo: "Mi cuenta", subtitulo: sesion.perfil.nombreCompleto + " · " + sesion.perfil.nombreUsuario, contenido: [
    h("div", { class: "formulario" }, campo("Contraseña actual", actual), campo("Contraseña nueva", nueva),
      campo("PIN de autorización (4 a 8 números)", pin, sesion.perfil.tienePin ? "Ya tenés PIN. Escribí uno nuevo solo si querés cambiarlo." : "Sirve para autorizar acciones de otros."),
      campo("Nombre de este equipo", equipo, "Aparece en Actividad del sistema."), h("div", { class: "completo" }, oscuro.nodo)),
  ], acciones: [{ texto: "Cerrar" }, { texto: "Guardar", clase: "btn-miel", accion: () => guardarMiCuenta(actual, nueva, pin, equipo, oscuro.input) }] });
}

async function guardarMiCuenta(actual, nueva, pin, equipo, oscuro) {
  try {
    localStorage.setItem("cantones.equipo", equipo.value.trim());
    localStorage.setItem("cantones.tema", oscuro.checked ? "oscuro" : "claro");
  } catch { /* sin almacenamiento */ }
  document.documentElement.dataset.tema = oscuro.checked ? "oscuro" : "claro";
  if (pin.value) { await api.post("/api/auth/yo/pin", { pin: pin.value }); avisar("PIN guardado.", "exito"); }
  if (nueva.value) {
    await api.post("/api/auth/yo/contrasena", { actual: actual.value, nueva: nueva.value });
    avisar("Contraseña cambiada. Volvé a ingresar.", "exito");
    setTimeout(() => { location.href = "/login.html"; }, 1200);
  }
}

function exigirCambioDeContrasena() {
  const actual = entrada({ type: "password", autocomplete: "current-password" });
  const nueva = entrada({ type: "password", autocomplete: "new-password" });
  dialogo({ titulo: "Cambiá tu contraseña", subtitulo: "Tu contraseña es temporal. Elegí una propia para continuar.",
    contenido: [h("div", { class: "formulario" }, campo("Contraseña temporal", actual), campo("Contraseña nueva", nueva))],
    alCerrar: () => { if (sesion.perfil.debeCambiarContrasena) location.href = "/login.html"; },
    acciones: [{ texto: "Cambiar", clase: "btn-miel", accion: async () => {
      await api.post("/api/auth/yo/contrasena", { actual: actual.value, nueva: nueva.value });
      sesion.perfil.debeCambiarContrasena = false;
      location.href = "/login.html";
    } }] });
}

function conectar() {
  $("#nav").addEventListener("click", (ev) => {
    const b = ev.target.closest("[data-vista]");
    if (b) irA(b.dataset.vista);
  });
  $("#btn-mas").addEventListener("click", menuMovil);
  $("#btn-alertas").addEventListener("click", verAlertas);
  $("#btn-cuenta").addEventListener("click", miCuenta);
  $("#btn-salir").addEventListener("click", async () => {
    try { await api.post("/api/auth/logout"); } finally { location.href = "/login.html"; }
  });
  document.addEventListener("ir-a", (ev) => irA(ev.detail));
  window.addEventListener("hashchange", () => irA(location.hash.replace("#/", "")));
  document.addEventListener("servidor", (ev) => {
    const { tema, datos } = ev.detail;
    if (tema === "alerta") registrarAlerta(datos);
    if (tema === "caja" || tema === "mandados") refrescarContadores();
  });
}

async function iniciar() {
  ponerIconos();
  configurarApi({ pedirAutorizacion });
  try {
    sesion.perfil = await api.get("/api/auth/yo");
  } catch {
    location.href = "/login.html";
    return;
  }
  aplicarTema(sesion.perfil.tema, sesion.perfil.letra);
  pintarUsuario(sesion.perfil);
  prepararMenu();
  conectar();
  conectarEventos();
  refrescarContadores();
  if (sesion.perfil.debeCambiarContrasena) exigirCambioDeContrasena();
  await irA(vistaInicial());
}

iniciar();
