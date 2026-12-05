// vistas/bitacora.js — Bitácora inalterable con filtros y verificación de la cadena de huellas.
"use strict";
import { h, poner, formato, avisar } from "../dom.js";
import { api } from "../api.js";
import { cabeceraPagina, tarjeta, tabla, paginacion, cargando, campo, entrada, selector, etiquetaEstado, boton, dialogo } from "../ui.js";

let cuerpo = null;
let sello = null;
const f = { pagina: 1 };
const NIVELES = { Info: ["Info", "azul"], Advertencia: ["Advertencia", "ambar"], Critico: ["Crítico", "rojo"] };

const COLUMNAS = [
  { titulo: "Fecha", valor: (r) => formato.fechaHora(r.fecha) },
  { titulo: "Usuario", valor: (r) => r.usuario },
  { titulo: "Módulo", valor: (r) => r.modulo, clase: "ocultar-movil" },
  { titulo: "Acción", valor: (r) => h("strong", {}, r.accion) },
  { titulo: "Descripción", valor: (r) => r.descripcion, clase: "ocultar-movil" },
  { titulo: "Nivel", valor: (r) => etiquetaEstado(NIVELES[r.nivel][0], NIVELES[r.nivel][1]) },
];

async function filtros() {
  const modulos = await api.get("/api/bitacora/modulos");
  const texto = entrada({ type: "search", placeholder: "Buscar en la descripción" });
  const modulo = selector([["", "Todos"], ...modulos.map((m) => [m, m])]);
  const nivel = selector([["", "Todos"], ["Info", "Info"], ["Advertencia", "Advertencia"], ["Critico", "Crítico"]]);
  const usuario = entrada({ placeholder: "usuario" });
  const desde = entrada({ type: "date" });
  const hasta = entrada({ type: "date" });
  const leer = () => { Object.assign(f, { texto: texto.value, modulo: modulo.value, nivel: nivel.value, usuario: usuario.value.trim().toLowerCase(), desde: desde.value, hasta: hasta.value, pagina: 1 }); cargar(); };
  let espera = null;
  for (const c of [texto, usuario]) c.addEventListener("input", () => { clearTimeout(espera); espera = setTimeout(leer, 300); });
  for (const c of [modulo, nivel, desde, hasta]) c.addEventListener("change", leer);
  return h("div", { class: "filtros" }, h("div", { class: "campo ancho" }, campo("Buscar", texto)), campo("Módulo", modulo), campo("Nivel", nivel),
    campo("Usuario", usuario), campo("Desde", desde), campo("Hasta", hasta));
}

function detalle(r) {
  dialogo({ titulo: r.accion, subtitulo: `${formato.fechaHora(r.fecha)} · ${r.usuario} · ${r.ip}`, contenido: [
    h("p", {}, r.descripcion), r.detalle ? h("pre", { class: "nota-campo" }, r.detalle) : null,
    h("p", { class: "nota-campo" }, `Registro #${r.id}. Nadie puede editarlo ni borrarlo desde el sistema.`)] });
}

async function cargar() {
  poner(cuerpo, cargando());
  try {
    const r = await api.get("/api/bitacora", { ...f, porPagina: 50 });
    poner(cuerpo, tabla(COLUMNAS, r.elementos, { alClic: detalle, vacio: "No hay registros con esos filtros." }),
      paginacion(r.pagina, r.total, r.porPagina, (p) => { f.pagina = p; cargar(); }));
  } catch (e) { avisar(e.message, "error"); }
}

async function verificar() {
  const v = await api.get("/api/bitacora/verificar");
  sello.className = "sello-estado " + (v.integra ? "ok" : "mal");
  sello.textContent = v.integra ? `✓ Íntegra · ${v.revisados} registros` : "✗ " + v.mensaje;
}

let pestanaActual = "registro";
let panelRegistro = null;
let panelActividad = null;
let actividad = null;
let sesionUsuario = null;

/** Dos pestañas: el registro de todo lo que pasó y quién está conectado ahora (antes era la pantalla «Actividad»). */
function pestanas() {
  const nav = h("div", { class: "pestanas", role: "tablist", "aria-label": "Bitácora" },
    h("button", { type: "button", role: "tab", "aria-selected": "true", dataset: { p: "registro" } }, "Qué pasó"),
    h("button", { type: "button", role: "tab", "aria-selected": "false", dataset: { p: "actividad" } }, "Quién está conectado"));
  nav.addEventListener("click", async (ev) => {
    const b = ev.target.closest("[data-p]");
    if (!b) return;
    pestanaActual = b.dataset.p;
    for (const x of nav.children) x.setAttribute("aria-selected", String(x === b));
    panelRegistro.hidden = pestanaActual !== "registro";
    panelActividad.hidden = pestanaActual !== "actividad";
    await mostrar();
  });
  return nav;
}

export async function montar(seccion, sesion) {
  sesionUsuario = sesion;
  cuerpo = h("div");
  sello = h("span", { class: "sello-estado aviso" }, "Sin verificar");
  panelRegistro = h("div", { class: "pila" }, await filtros(), tarjeta(null, cuerpo));
  panelActividad = h("div", { hidden: true });
  poner(seccion, h("div", { class: "pagina" },
    cabeceraPagina("Bitácora", "Quién hizo qué, cuándo y desde dónde. Nadie puede borrar ni cambiar un registro.",
      sello, boton("Verificar", "btn-borde", verificar, "escudo")), pestanas(), panelRegistro, panelActividad));
}

export async function mostrar() {
  if (pestanaActual === "actividad") {
    if (!actividad) {
      actividad = await import("./actividad.js");
      await actividad.montar(panelActividad, sesionUsuario);
    }
    await actividad.mostrar();
    return;
  }
  await cargar();
  await verificar();
}
