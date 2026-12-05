// vistas.js — Pantalla de cocina: colores por tiempo y sonido de comanda nueva.
"use strict";
import { h, poner, icono, cordobas, avisar, duracion } from "./dom.js";
import { api } from "./api.js";
import { estado } from "./estado.js";

const $ = (s) => document.querySelector(s);

// ---------- Cocina ----------

let contexto = null;

export function sonarCocina() {
  if (estado.negocio.sonidoCocina === false) return;
  try {
    contexto ??= new AudioContext();
    for (const [i, f] of [[0, 880], [0.18, 1320]]) {
      const o = contexto.createOscillator();
      const g = contexto.createGain();
      o.frequency.value = f;
      g.gain.setValueAtTime(0.25, contexto.currentTime + i);
      g.gain.exponentialRampToValueAtTime(0.001, contexto.currentTime + i + 0.35);
      o.connect(g).connect(contexto.destination);
      o.start(contexto.currentTime + i);
      o.stop(contexto.currentTime + i + 0.4);
    }
  } catch { /* el navegador no deja sonar sin un toque previo */ }
}

function claseComanda(p) {
  if (p.estadoCocina === "Listo") return "listo";
  const m = p.minutosEnCocina ?? 0;
  return m >= (estado.negocio.cocinaRojo || 20) ? "tarde" : m >= (estado.negocio.cocinaAmarillo || 10) ? "media" : "";
}

function comanda(p) {
  const listo = p.estadoCocina === "Listo";
  return h("article", { class: "comanda " + claseComanda(p), dataset: { orden: p.id } },
    h("div", { class: "cab" }, h("div", {}, h("span", {}, p.titulo), h("span", {}, duracion(p.minutosEnCocina ?? 0))),
      h("small", {}, (p.nombreCliente || p.nombreEmpleado) + (listo ? " · listo ✓" : p.pagado ? " · pagado" : ""))),
    h("ul", {}, p.items.filter((i) => i.cantidadEnviada > 0).map((i) => h("li", {}, i.cantidadEnviada + " × " + i.nombre,
      i.modificadores || i.nota ? h("small", {}, [i.modificadores, i.nota].filter(Boolean).join(" · ")) : null))),
    listo ? null : h("button", { type: "button", class: "btn btn-verde-lleno", dataset: { accion: "listo" } }, icono("check"), "Listo"));
}

export async function pintarCocina() {
  const lista = await api.get("/api/cocina");
  const enCurso = lista.filter((p) => p.estadoCocina !== "Listo");
  const tarde = enCurso.filter((p) => (p.minutosEnCocina ?? 0) >= (estado.negocio.cocinaRojo || 20)).length;
  const promedio = enCurso.length ? Math.round(enCurso.reduce((s, p) => s + (p.minutosEnCocina ?? 0), 0) / enCurso.length) : 0;
  poner($("#cocina-resumen"),
    h("span", {}, "En preparación ", h("b", {}, String(enCurso.length))),
    h("span", {}, "Retrasados ", h("b", {}, String(tarde))),
    h("span", {}, "Espera promedio ", h("b", {}, promedio + " min")));
  poner($("#comandas"), lista.length ? lista.map(comanda) : h("p", { class: "cocina-vacia" }, "Cocina al día. No hay órdenes pendientes."));
}

// ---------- Eventos ----------

export function conectarVistas() {
  $("#comandas").addEventListener("click", async (ev) => {
    const b = ev.target.closest("[data-accion='listo']");
    if (!b) return;
    try { await api.post("/api/cocina/" + b.closest("[data-orden]").dataset.orden + "/listo"); await pintarCocina(); }
    catch (e) { avisar(e.message, "error"); }
  });
}
