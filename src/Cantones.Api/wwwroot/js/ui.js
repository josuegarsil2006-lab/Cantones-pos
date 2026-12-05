// ui.js — Componentes comunes: diálogos, PIN de autorización, tablas, paginación y campos.
// Todos los paneles usan estos mismos componentes para verse y comportarse igual.
"use strict";
import { h, poner, icono, avisar } from "./dom.js";
import { api } from "./api.js";

/** Abre un diálogo nuevo (se pueden encimar: por ejemplo el PIN sobre el cobro). */
export function dialogo({ titulo, subtitulo = "", contenido = [], acciones = [], clase = "", alCerrar = null }) {
  const d = h("dialog", { class: clase, "aria-label": titulo });
  const cerrar = h("button", { type: "button", class: "cerrar", "aria-label": "Cerrar" }, "×");
  const pie = h("div", { class: "dialogo-pie" });
  const caja = h("div", { class: "dialogo" },
    h("div", { class: "dialogo-cab" }, h("div", {}, h("h2", {}, titulo), subtitulo ? h("p", {}, subtitulo) : null), cerrar),
    contenido, acciones.length ? pie : null);
  for (const a of acciones) pie.append(botonAccion(a, d));
  cerrar.addEventListener("click", () => d.close());
  d.addEventListener("close", () => { d.remove(); if (alCerrar) alCerrar(); });
  d.append(caja);
  document.body.append(d);
  d.showModal();
  return d;
}

function botonAccion(a, d) {
  const b = h("button", { type: a.tipo || "button", class: "btn " + (a.clase || "btn-borde") }, a.texto);
  b.addEventListener("click", async () => {
    if (!a.accion) { d.close(); return; }
    b.disabled = true;
    try {
      const cerrar = await a.accion(d);
      if (cerrar !== false) d.close();
    } catch (e) {
      avisar(e.message, "error");
    } finally {
      b.disabled = false;
    }
  });
  return b;
}

/** Pregunta sí/no. */
export function confirmar(titulo, texto, textoSi = "Sí, continuar") {
  return new Promise((resolver) => {
    let respuesta = false;
    dialogo({ titulo, subtitulo: texto, alCerrar: () => resolver(respuesta),
      acciones: [{ texto: "Volver" }, { texto: textoSi, clase: "btn-peligro", accion: () => { respuesta = true; } }] });
  });
}

/** Pide un texto (por ejemplo el motivo de una anulación) con largo mínimo. */
export function pedirTexto({ titulo, subtitulo = "", etiqueta = "Motivo", minimo = 5, boton = "Continuar", tipo = "textarea", valor = "" }) {
  return new Promise((resolver) => {
    let resultado = null;
    const campoTexto = h(tipo === "textarea" ? "textarea" : "input", { class: "entrada", id: "pt-texto", maxlength: 300, autocomplete: "off", type: tipo === "textarea" ? null : tipo });
    campoTexto.value = valor;
    dialogo({ titulo, subtitulo, alCerrar: () => resolver(resultado),
      contenido: [h("div", { class: "campo" }, h("label", { for: "pt-texto" }, etiqueta), campoTexto)],
      acciones: [{ texto: "Cancelar" }, { texto: boton, clase: "btn-miel", accion: () => {
        const v = campoTexto.value.trim();
        if (v.length < minimo) { avisar(`Escribí al menos ${minimo} caracteres.`, "error"); return false; }
        resultado = v;
        return true;
      } }] });
    setTimeout(() => campoTexto.focus(), 50);
  });
}

/** PIN de autorización: elige quién autoriza y escribe su PIN en el teclado. */
export async function pedirAutorizacion(accion, permiso) {
  const personas = await api.get("/api/autorizadores/" + encodeURIComponent(permiso || "AplicarDescuentos"));
  if (!personas.length) {
    avisar("No hay ningún gerente con PIN configurado. El administrador lo configura en Usuarios.", "error");
    return null;
  }
  return new Promise((resolver) => {
    const estado = { usuarioId: personas[0].id, pin: "", resultado: null };
    const d = dialogo({ titulo: "Autorización de gerente", subtitulo: "Para " + accion + ".", clase: "dialogo-pin",
      alCerrar: () => resolver(estado.resultado), contenido: contenidoPin(personas, estado, () => enviar()) });
    function enviar() {
      if (estado.pin.length < 4) return;
      estado.resultado = { usuarioId: estado.usuarioId, pin: estado.pin };
      d.close();
    }
  });
}

function contenidoPin(personas, estado, enviar) {
  const puntos = h("div", { class: "pin-puntos", "aria-live": "polite" });
  const pintar = () => poner(puntos, Array.from({ length: Math.max(4, estado.pin.length) }, (_, i) => h("i", { class: i < estado.pin.length ? "lleno" : "" })));
  pintar();
  const quien = h("div", { class: "autorizadores", role: "group", "aria-label": "Quién autoriza" },
    personas.map((p, i) => h("button", { type: "button", class: "chip", "aria-pressed": String(i === 0), dataset: { id: p.id } }, p.nombre)));
  quien.addEventListener("click", (ev) => {
    const b = ev.target.closest("[data-id]");
    if (!b) return;
    estado.usuarioId = Number(b.dataset.id);
    for (const x of quien.children) x.setAttribute("aria-pressed", String(x === b));
  });
  const teclas = ["1", "2", "3", "4", "5", "6", "7", "8", "9", "⌫", "0", "OK"];
  const teclado = h("div", { class: "teclado" }, teclas.map((t) => h("button", { type: "button", dataset: { t }, "aria-label": t === "⌫" ? "Borrar" : t }, t)));
  const tocar = (t) => {
    if (t === "OK") return enviar();
    estado.pin = t === "⌫" ? estado.pin.slice(0, -1) : (estado.pin + t).slice(0, 8);
    pintar();
  };
  teclado.addEventListener("click", (ev) => { const b = ev.target.closest("[data-t]"); if (b) tocar(b.dataset.t); });
  teclado.addEventListener("keydown", (ev) => { if (/^\d$/.test(ev.key)) tocar(ev.key); if (ev.key === "Backspace") tocar("⌫"); if (ev.key === "Enter") tocar("OK"); });
  setTimeout(() => teclado.querySelector("button")?.focus(), 50);
  return [quien, puntos, teclado, h("p", { class: "nota-campo" }, "El PIN nunca se guarda en este equipo. Cada uso queda en la bitácora.")];
}

/** Tabla de datos: columnas = [{ titulo, valor(fila), clase }]. */
export function tabla(columnas, filas, { alClic = null, claseFila = null, vacio: textoVacio = "No hay datos para mostrar." } = {}) {
  if (!filas.length) return vacio(textoVacio);
  const cuerpo = h("tbody", {}, filas.map((f, i) => {
    const tr = h("tr", { class: [alClic ? "clic" : "", claseFila ? claseFila(f) : ""].join(" ").trim() || null, dataset: { i } },
      columnas.map((c) => h("td", { class: c.clase || null }, c.valor(f))));
    if (alClic) { tr.tabIndex = 0; }
    return tr;
  }));
  if (alClic) {
    const ir = (ev) => { const tr = ev.target.closest("tr[data-i]"); if (tr) alClic(filas[Number(tr.dataset.i)]); };
    cuerpo.addEventListener("click", (ev) => { if (!ev.target.closest("button")) ir(ev); });
    cuerpo.addEventListener("keydown", (ev) => { if (ev.key === "Enter") ir(ev); });
  }
  return h("div", { class: "tabla-envoltura" }, h("table", { class: "tabla-datos" },
    h("thead", {}, h("tr", {}, columnas.map((c) => h("th", { class: c.clase || null, scope: "col" }, c.titulo)))), cuerpo));
}

export function paginacion(pagina, total, porPagina, alCambiar) {
  const paginas = Math.max(1, Math.ceil(total / porPagina));
  const ant = h("button", { type: "button", class: "btn btn-borde", disabled: pagina <= 1 }, "← Anterior");
  const sig = h("button", { type: "button", class: "btn btn-borde", disabled: pagina >= paginas }, "Siguiente →");
  ant.addEventListener("click", () => alCambiar(pagina - 1));
  sig.addEventListener("click", () => alCambiar(pagina + 1));
  return h("div", { class: "paginacion" }, h("span", {}, `${total} ${total === 1 ? "registro" : "registros"} · página ${pagina} de ${paginas}`), h("div", { class: "botones" }, ant, sig));
}

export function cargando() {
  return h("div", { class: "cargando", role: "status", "aria-label": "Cargando" }, h("div", { class: "girador" }));
}

export function vacio(texto, nombreIcono = "lista") {
  return h("div", { class: "vacio-bonito" }, icono(nombreIcono), h("p", {}, texto));
}

export function campo(etiqueta, control, nota = "") {
  if (!control.id) control.id = "c-" + Math.random().toString(36).slice(2, 9);
  return h("div", { class: "campo" }, h("label", { for: control.id }, etiqueta), control, nota ? h("p", { class: "nota-campo" }, nota) : null);
}

export function entrada(atributos = {}, valor = "") {
  const el = h("input", { class: "entrada", autocomplete: "off", ...atributos });
  el.value = valor ?? "";
  return el;
}

export function selector(opciones, valor = "") {
  const s = h("select", { class: "entrada" }, opciones.map(([v, t]) => h("option", { value: v }, t)));
  if (valor !== "" && valor !== null && valor !== undefined) s.value = String(valor);
  return s;
}

export function interruptor(etiqueta, marcado) {
  const input = h("input", { type: "checkbox", role: "switch" });
  input.checked = Boolean(marcado);
  const label = h("label", { class: "interruptor" }, h("span", {}, etiqueta), input);
  return { nodo: label, input };
}

export function etiquetaEstado(texto, tipo) {
  return h("span", { class: "etiqueta " + tipo }, texto);
}

/** Ejecuta una carga y muestra el error en la misma tarjeta si falla. */
export async function cargarEn(contenedor, funcion) {
  poner(contenedor, cargando());
  try {
    await funcion();
  } catch (e) {
    poner(contenedor, vacio(e.message, "escudo"));
  }
}

/** Encabezado de página igual en todos los paneles. */
export function cabeceraPagina(titulo, descripcion, ...acciones) {
  return h("div", { class: "pagina-cab" }, h("div", {}, h("h1", {}, titulo), descripcion ? h("p", {}, descripcion) : null),
    acciones.length ? h("div", { class: "acciones" }, acciones) : null);
}

export function boton(texto, clase, alHacerClic, nombreIcono = null) {
  const b = h("button", { type: "button", class: "btn " + clase }, nombreIcono ? icono(nombreIcono) : null, texto);
  b.addEventListener("click", async () => {
    b.disabled = true;
    try { await alHacerClic(); } catch (e) { avisar(e.message, "error"); } finally { b.disabled = false; }
  });
  return b;
}

export function tarjeta(titulo, ...contenido) {
  return h("section", { class: "tarjeta" }, titulo ? h("h2", {}, titulo) : null, contenido);
}

/** Escucha avisos del servidor mientras la sección está visible, juntando varios en uno. */
export function alServidor(seccion, temas, funcion) {
  let espera = null;
  document.addEventListener("servidor", (ev) => {
    if (seccion.hidden || !temas.includes(ev.detail.tema)) return;
    clearTimeout(espera);
    espera = setTimeout(funcion, 400);
  });
}
