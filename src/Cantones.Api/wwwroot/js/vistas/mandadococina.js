// vistas/mandadococina.js — "Mandado a cocina" (como el sistema anterior): todo lo que se mandó a cocina,
// cuánto vale, quién lo mandó, el historial por día y los platos sumados. Se puede borrar un envío hecho por error.
"use strict";
import { h, poner, cordobas, formato, avisar } from "../dom.js";
import { api } from "../api.js";
import { cabeceraPagina, tarjeta, tabla, cargando, vacio, alServidor, boton, confirmar } from "../ui.js";
import { rangoFechas, cifra } from "./comun.js";

let ses = null;
let cuerpo = null;
let rango = null;

async function borrar(e) {
  if (!(await confirmar("Borrar envío", `${e.titulo} de las ${formato.hora(e.fecha)} (${cordobas(e.monto)}). Solo si se mandó por error. Queda en la bitácora.`, "Borrar envío"))) return;
  await api.borrar("/api/mandado-cocina/" + e.id);
  avisar("Envío borrado.", "exito");
  await cargar();
}

function envio(e) {
  return h("article", { class: "envio" + (e.esAgregado ? " agregado" : "") },
    h("div", { class: "envio-cab" },
      h("span", {}, h("strong", {}, e.titulo), e.cliente ? h("small", {}, " · " + e.cliente) : null, e.esAgregado ? h("span", { class: "etiqueta ambar" }, "Agregado") : null),
      h("span", { class: "hora" }, formato.fechaHora(e.fecha))),
    h("ul", { class: "envio-platos" }, e.lineas.map((l) => h("li", {}, l))),
    h("div", { class: "envio-pie" }, h("small", {}, `Mandó ${e.usuario} · ${e.unidades} platos`), h("b", {}, cordobas(e.monto)),
      ses.tiene("VerBitacora") ? boton("Borrar", "btn-texto peligro", () => borrar(e), "basura") : null));
}

function pintar(d) {
  poner(cuerpo,
    h("div", { class: "kpis tres" },
      cifra("Total mandado", cordobas(d.monto), "valor de lo que salió a cocina", { destacado: true, nombreIcono: "fuego" }),
      cifra("Envíos", formato.numero(d.envios), "veces que se mandó a cocina", { nombreIcono: "lista" }),
      cifra("Platos", formato.numero(d.unidades), "unidades en total", { nombreIcono: "cocina" })),
    h("div", { class: "rejilla dos" },
      tarjeta("Historial por día", tabla([
        { titulo: "Día", valor: (x) => h("strong", {}, formato.fecha(x.dia)) },
        { titulo: "Envíos", valor: (x) => formato.numero(x.envios), clase: "der" },
        { titulo: "Platos", valor: (x) => formato.numero(x.unidades), clase: "der" },
        { titulo: "Total", valor: (x) => cordobas(x.monto), clase: "der fuerte" },
      ], d.dias, { vacio: "No hay días con envíos en este período." })),
      tarjeta("Platos mandados", tabla([
        { titulo: "Plato", valor: (p) => p.nombre },
        { titulo: "Cantidad", valor: (p) => h("strong", {}, formato.numero(p.cantidad)), clase: "der" },
      ], d.platos, { vacio: "En este período no se mandó nada." }))),
    tarjeta("Cada envío", d.eventos.length ? h("div", { class: "envios" }, d.eventos.map(envio)) : vacio("Todavía no hay envíos en este período.", "cocina")));
}

async function cargar() {
  const { desde, hasta } = rango.valor();
  poner(cuerpo, cargando());
  try {
    pintar(await api.get("/api/mandado-cocina", { desde, hasta }));
  } catch (e) {
    poner(cuerpo, vacio(e.message, "escudo"));
  }
}

export async function montar(seccion, sesion) {
  ses = sesion;
  rango = rangoFechas(cargar, { inicial: "hoy", atajos: ["hoy", "ayer", "semana", "mes"] });
  cuerpo = h("div", { class: "pila" }, cargando());
  poner(seccion, h("div", { class: "pagina" },
    cabeceraPagina("Mandado a cocina", "Platos enviados a cocina por día y su total."), h("div", { class: "tarjeta" }, rango.nodo), cuerpo));
  alServidor(seccion, ["cocina"], cargar);
}

export async function mostrar() {
  await cargar();
}
