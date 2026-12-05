// vistas/actividad.js — Pestaña «Quién está conectado» de la Bitácora: quién está conectado, en qué equipo y pantalla, e intentos fallidos.
"use strict";
import { h, poner, formato, avisar } from "../dom.js";
import { api } from "../api.js";
import { tarjeta, tabla, cargando, confirmar, etiquetaEstado, boton, alServidor } from "../ui.js";

let sesiones = null;
let intentos = null;
let ses = null;

async function cerrarSesion(s) {
  if (!(await confirmar(`¿Cerrar la sesión de ${s.nombre}?`, `${s.equipo} · ${s.ip}. Saldrá del sistema de inmediato.`, "Cerrar sesión"))) return;
  await api.post(`/api/actividad/sesiones/${s.id}/cerrar`);
  avisar("Sesión cerrada.", "exito");
  await cargar();
}

function columnasSesiones() {
  return [
    { titulo: "Persona", valor: (s) => h("span", {}, h("strong", {}, s.nombre), s.esLaMia ? h("small", { class: "nota-campo" }, " (vos)") : null) },
    { titulo: "Equipo", valor: (s) => s.equipo },
    { titulo: "IP", valor: (s) => s.ip, clase: "ocultar-movil" },
    { titulo: "Pantalla", valor: (s) => s.modulo || "—", clase: "ocultar-movil" },
    { titulo: "Actividad", valor: (s) => s.minutosInactivo < 2 ? etiquetaEstado("Activo ahora", "verde") : etiquetaEstado(`hace ${s.minutosInactivo} min`, s.minutosInactivo > 60 ? "rojo" : "ambar") },
    { titulo: "Desde", valor: (s) => formato.fechaHora(s.inicio), clase: "ocultar-movil" },
    { titulo: "", valor: (s) => (s.esLaMia || !ses.tiene("GestionarUsuarios") ? "" : boton("Cerrar", "btn-peligro", () => cerrarSesion(s))), clase: "der" },
  ];
}

async function cargar() {
  poner(sesiones, cargando());
  try {
    const [lista, fallidos] = await Promise.all([api.get("/api/actividad/sesiones"), api.get("/api/actividad/intentos")]);
    poner(sesiones, tabla(columnasSesiones(), lista, { vacio: "No hay sesiones abiertas." }));
    poner(intentos, tabla([
      { titulo: "Fecha", valor: (i) => formato.fechaHora(i.fecha) },
      { titulo: "Usuario intentado", valor: (i) => i.usuario },
      { titulo: "IP", valor: (i) => i.ip },
      { titulo: "Detalle", valor: (i) => i.descripcion, clase: "ocultar-movil" },
    ], fallidos, { vacio: "Sin intentos fallidos en los últimos 7 días." }));
  } catch (e) { avisar(e.message, "error"); }
}

export async function montar(seccion, sesion) {
  ses = sesion;
  sesiones = h("div");
  intentos = h("div");
  poner(seccion, h("div", { class: "pila" },
    h("p", { class: "texto-suave" }, "Sesiones abiertas en cada equipo. Si un equipo se pierde o alguien se va, cerrás su sesión al instante."),
    tarjeta("Sesiones activas", sesiones), tarjeta("Intentos de ingreso fallidos (7 días)", intentos)));
  alServidor(seccion, ["alerta"], cargar);
}

export async function mostrar() {
  await cargar();
}
