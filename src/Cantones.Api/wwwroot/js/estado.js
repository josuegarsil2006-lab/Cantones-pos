// estado.js — Datos compartidos de la pantalla de Ventas y un aviso simple de "algo cambió".
"use strict";

export const estado = {
  usuario: null,
  negocio: { nombre: "", tipoCambioDolar: 36.6, bancos: [] },
  menu: { categorias: [], productos: [], masVendidos: [] },
  productosPorId: new Map(),
  pedido: null,
  /** Mesa, ParaLlevar, Delivery, VentaRapida o Pendientes (la pestaña de abajo que está elegida). */
  tipo: "VentaRapida",
  /** "menu" muestra los platos; "mapa" muestra los cuadritos de mesas, pedidos, delivery o pendientes. */
  modo: "menu",
  categoria: "",
  busqueda: "",
  vista: "ventas",
};

/** La pestaña de abajo que el cajero eligió: después de cada venta se vuelve a ella, y se recuerda aunque salga de Ventas. */
const CLAVE_PESTANA = "cantones.pestana";
const PESTANAS = ["VentaRapida", "Mesa", "ParaLlevar", "Delivery", "Pendientes"];
estado.pestana = "VentaRapida";
try {
  const guardada = sessionStorage.getItem(CLAVE_PESTANA);
  if (PESTANAS.includes(guardada)) estado.pestana = guardada;
} catch { /* sin almacenamiento: queda en Venta rápida */ }

export function elegirPestana(tipo) {
  estado.pestana = tipo;
  try { sessionStorage.setItem(CLAVE_PESTANA, tipo); } catch { /* no pasa nada */ }
}

/** Deja la pantalla en la pestaña elegida (Venta rápida = platos; las demás = su tablero). */
export function volverAPestana() {
  estado.tipo = estado.pestana;
  estado.modo = estado.pestana === "VentaRapida" ? "menu" : "mapa";
}
volverAPestana();

const oyentes = new Set();

/** Se llama cuando el pedido o los pedidos abiertos cambian. */
export function alCambiar(fn) {
  oyentes.add(fn);
}

export function avisarCambio() {
  for (const fn of oyentes) fn();
}

export const NOMBRE_TIPO = {
  Mesa: "Mesa",
  ParaLlevar: "Para llevar",
  Delivery: "Delivery",
  VentaRapida: "Venta rápida",
  Pendientes: "Pendiente",
};

const IMAGENES = [
  [/camar/i, "camaron"], [/chop|choup/i, "chopsuey"], [/alita/i, "alitas"], [/especial/i, "especial"],
  [/dedito|pollo/i, "pollo"], [/\bres\b/i, "res"], [/papa/i, "papas"],
  [/bebida|refresco|gaseosa|jugo|coca|agua|t[eé]\b|fresco|hic/i, "bebida"],
];

/** Foto real del producto o, si no tiene, una ilustración según el nombre. */
export function fotoDe(p) {
  if (p.fotoRuta) return p.fotoRuta;
  return ilustracionDe(p.nombre + " " + p.categoria);
}

export function ilustracionDe(texto) {
  const hallado = IMAGENES.find(([re]) => re.test(texto));
  return "/img/platos/" + (hallado ? hallado[1] : "arroz") + ".svg";
}

let cola = Promise.resolve();

/** Ejecuta las acciones una tras otra: dos toques rápidos no crean dos órdenes. */
export function enCola(accion) {
  const siguiente = cola.then(accion, accion);
  cola = siguiente.catch(() => {});
  return siguiente;
}
