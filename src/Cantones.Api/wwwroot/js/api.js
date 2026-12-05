// api.js — Única puerta hacia el servidor. Agrega el encabezado anti-CSRF, traduce errores y,
// si el servidor pide autorización (428), abre el diálogo del PIN y reintenta.
"use strict";

export class ErrorApi extends Error {
  constructor(mensaje, estado, datos) {
    super(mensaje);
    this.estado = estado;
    this.datos = datos;
  }
}

const config = { modulo: "", pedirAutorizacion: null };

/** Permite a la app avisar qué pantalla está usando y quién pide el PIN. */
export function configurarApi(opciones) {
  Object.assign(config, opciones);
}

function equipo() {
  try { return localStorage.getItem("cantones.equipo") || ""; } catch { return ""; }
}

async function pedir(metodo, ruta, cuerpo) {
  const opciones = { method: metodo, credentials: "same-origin", headers: { Accept: "application/json" } };
  if (config.modulo) opciones.headers["X-Modulo"] = config.modulo;
  const nombreEquipo = equipo();
  if (nombreEquipo) opciones.headers["X-Equipo"] = nombreEquipo;
  if (metodo !== "GET") opciones.headers["X-Cantones"] = "1";
  if (cuerpo !== undefined) {
    opciones.headers["Content-Type"] = "application/json";
    opciones.body = JSON.stringify(cuerpo);
  }
  let r;
  try {
    r = await fetch(ruta, opciones);
  } catch {
    throw new ErrorApi("Sin conexión con el servidor. No se guardó nada: revisá la red y volvé a intentar.", 0);
  }
  return leerRespuesta(r, metodo, ruta, cuerpo);
}

async function leerRespuesta(r, metodo, ruta, cuerpo) {
  if (r.status === 401 && !location.pathname.endsWith("login.html") && location.pathname !== "/") {
    location.href = "/login.html";
    throw new ErrorApi("Tu sesión terminó.", 401);
  }
  const texto = await r.text();
  let datos = null;
  try { datos = texto ? JSON.parse(texto) : null; } catch { datos = null; }
  if (r.status === 428 && datos && datos.autorizacion && config.pedirAutorizacion && cuerpo !== undefined) {
    const aut = await config.pedirAutorizacion(datos.accion, datos.permiso);
    if (!aut) throw new ErrorApi("Se canceló la autorización.", 428, datos);
    return pedir(metodo, ruta, { ...cuerpo, autorizacion: aut });
  }
  if (!r.ok) throw new ErrorApi(mensajeDeError(r.status, datos), r.status, datos);
  return datos;
}

function mensajeDeError(estado, datos) {
  if (datos && typeof datos.error === "string") return datos.error;
  if (estado === 403) return "No tenés permiso para hacer eso.";
  if (estado === 400) return "Revisá los datos: hay un campo vacío o con formato incorrecto.";
  if (estado === 429) return "Demasiadas solicitudes. Esperá un minuto.";
  if (estado === 404) return "El servidor que está abierto es una versión vieja y no tiene esta pantalla. Cerrá el programa viejo y abrilo de nuevo.";
  if (estado >= 500) return "El servidor tuvo un problema y no se guardó nada. Quedó anotado en Red e impresora → Diagnóstico.";
  return "Ocurrió un error. Intentá de nuevo.";
}

function consulta(params) {
  const q = new URLSearchParams();
  for (const [k, v] of Object.entries(params || {})) if (v !== null && v !== undefined && v !== "") q.set(k, v);
  const s = q.toString();
  return s ? "?" + s : "";
}

/** Sube un archivo (foto de producto, respaldo del sistema anterior) como formulario. */
async function subir(ruta, archivo, campo = "archivo") {
  const datos = new FormData();
  datos.append(campo, archivo);
  const headers = { Accept: "application/json", "X-Cantones": "1" };
  if (config.modulo) headers["X-Modulo"] = config.modulo;
  let r;
  try {
    r = await fetch(ruta, { method: "POST", credentials: "same-origin", headers, body: datos });
  } catch {
    throw new ErrorApi("Sin conexión con el servidor. No se subió el archivo.", 0);
  }
  return leerRespuesta(r, "POST", ruta, undefined);
}

export const api = {
  subir,
  get: (ruta, params) => pedir("GET", ruta + consulta(params)),
  post: (ruta, cuerpo) => pedir("POST", ruta, cuerpo ?? {}),
  put: (ruta, cuerpo) => pedir("PUT", ruta, cuerpo ?? {}),
  borrar: (ruta) => pedir("DELETE", ruta),
};
