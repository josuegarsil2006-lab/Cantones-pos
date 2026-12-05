// vistas/ajustes.js — Centro de Ajustes: cada tarjeta cambia algo real del sistema, sin tocar código.
// Cada valor se valida otra vez en el servidor y cada cambio queda en la bitácora con el antes y el después.
"use strict";
import { h, poner, formato, avisar, icono } from "../dom.js";
import { api } from "../api.js";
import { cabeceraPagina, cargando, campo, entrada, selector, interruptor, dialogo, boton } from "../ui.js";

const ICONOS = { negocio: "tienda", moneda: "dolar", factura: "imprimir", ventas: "ventas", delivery: "delivery", caja: "efectivo",
  seguridad: "candado", respaldos: "nube", apariencia: "paleta" };

const ETIQUETAS = {
  nombreComercial: "Nombre comercial (sale en la factura)", razonSocial: "Razón social", ruc: "RUC", direccionLinea1: "Dirección (línea 1)",
  direccionLinea2: "Dirección (línea 2)", telefono: "Teléfono", mensajeFinal1: "Mensaje final 1", mensajeFinal2: "Mensaje final 2",
  tipoCambioDolar: "Tipo de cambio del dólar (C$ por US$ 1)", aceptarDolares: "Aceptar pagos en dólares", bancos: "Bancos para transferencias (uno por línea)",
  impresoraCaja: "Impresora de facturas (caja)", impresoraCocina: "Impresora de cocina", impresoraGaveta: "Impresora donde está la gaveta",
  imprimirAlCobrar: "Imprimir la factura al cobrar", imprimirComandaAlEnviar: "Imprimir la comanda al mandar a cocina",
  hojaDeEntregaEnDelivery: "Imprimir la hoja de entrega en los delivery", mostrarLogo: "Mostrar el logo", mostrarRuc: "Mostrar el RUC",
  mostrarCajero: "Mostrar «Le atendió»", marcarCopiaEnReimpresion: "Marcar las reimpresiones como COPIA",
  permitirDescuentos: "Permitir descuentos", descuentoMaximoPorcentaje: "Descuento máximo (%)", permitirPagosMixtos: "Permitir pagar con dos formas a la vez",
  permitirFiado: "Permitir «Pendiente de pago» (fiado)", minutosAlertaCuentaAbierta: "Avisar si una cuenta lleva abierta más de (minutos)",
  tarifaEnvio: "Tarifa de envío (C$)", repartidores: "Repartidores (uno por línea)",
  fondoInicial: "Fondo inicial de la caja (C$)", billetes: "Billetes y monedas en córdobas", billetesDolar: "Billetes en dólares",
  horasSesion: "Duración máxima de la sesión (horas)", intentosMaximos: "Intentos de contraseña antes de bloquear", minutosBloqueo: "Minutos de bloqueo",
  longitudMinimaContrasena: "Largo mínimo de contraseña", exigirMayuscula: "Exigir una mayúscula", exigirSimbolo: "Exigir un símbolo",
  minutosInactividadCierre: "Cerrar sesión tras inactividad (minutos, 0 = nunca)",
  automatico: "Respaldo automático", cadaHoras: "Cada cuántas horas", copiasConservadas: "Copias que se guardan", carpetaExterna: "Carpeta de Google Drive (nube)",
  tema: "Tema", tamanoLetra: "Tamaño de letra",
};

const OPCIONES = {
  tema: [["claro", "Claro"], ["oscuro", "Oscuro"]], tamanoLetra: [["normal", "Normal"], ["grande", "Grande"]],
};

const OTRAS = [
  { vista: "productos", icono: "cuadros", titulo: "Productos y precios", texto: "Menú, categorías, fotos y ofertas" },
  { vista: "usuarios", icono: "escudo", titulo: "Usuarios y permisos", texto: "Cajeros, gerentes, contraseñas y PIN" },
  { vista: "red", icono: "imprimir", titulo: "Red, impresoras y nube", texto: "Otra computadora, impresoras, respaldo e historial" },
];

let secciones = [];
let rejilla = null;

/** Crea el control correcto según el tipo del valor (interruptor, número, texto, lista). */
function control(clave, valor) {
  const etiqueta = ETIQUETAS[clave] || clave;
  if (typeof valor === "boolean") { const i = interruptor(etiqueta, valor); return { nodo: i.nodo, completo: false, leer: () => i.input.checked }; }
  if (Array.isArray(valor)) {
    const t = h("textarea", { class: "entrada", rows: Math.min(8, Math.max(3, valor.length + 1)) });
    t.value = valor.join("\n");
    const numeros = valor.length && typeof valor[0] === "number";
    return { nodo: campo(etiqueta, t), completo: true, leer: () => t.value.split(/\n|,/).map((x) => x.trim()).filter(Boolean).map((x) => (numeros ? Number(x) : x)) };
  }
  if (OPCIONES[clave]) { const s = selector(OPCIONES[clave], String(valor)); return { nodo: campo(etiqueta, s), completo: false, leer: () => (typeof valor === "number" ? Number(s.value) : s.value) }; }
  if (typeof valor === "number") { const n = entrada({ type: "number", step: "any", inputmode: "decimal" }, valor); return { nodo: campo(etiqueta, n), completo: false, leer: () => Number(n.value || 0) }; }
  const largo = false;
  const t = largo ? h("textarea", { class: "entrada", rows: 4 }) : entrada({ maxlength: 260 });
  t.value = valor ?? "";
  return { nodo: campo(etiqueta, t), completo: largo, leer: () => t.value };
}

function vistaPrevia(valores) {
  const l = (t, clase = "") => (t ? h("p", { class: "l centro " + clase }, t) : null);
  return h("div", { class: "tarjeta" }, h("h2", {}, "Así sale en la factura"),
    l(valores.nombreComercial, "fuerte"), l(valores.direccionLinea1), l(valores.direccionLinea2), l(valores.ruc ? "RUC " + valores.ruc : ""), l(valores.telefono),
    h("hr", { class: "separador" }), l(valores.mensajeFinal1), l(valores.mensajeFinal2, "fuerte"));
}

function abrirSeccion(s) {
  const valores = s.valores;
  const controles = Object.entries(valores).map(([k, v]) => [k, control(k, v)]);
  const formulario = h("div", { class: "formulario" }, controles.map(([, c]) => (c.completo ? h("div", { class: "completo" }, c.nodo) : c.nodo)));
  const acciones = [{ texto: "Cancelar" }, { texto: "Guardar", clase: "btn-miel", accion: async () => {
    const datos = Object.fromEntries(controles.map(([k, c]) => [k, c.leer()]));
    await api.put("/api/ajustes/" + s.clave, datos);
    avisar("Ajustes guardados. Ya están funcionando.", "exito");
    if (s.clave === "apariencia") {
      document.documentElement.dataset.tema = datos.tema;
      document.documentElement.dataset.letra = datos.tamanoLetra;
    }
    await cargar();
  } }];
  dialogo({ titulo: s.titulo, subtitulo: s.descripcion + (s.actualizadoEn ? ` · Último cambio ${formato.fechaHora(s.actualizadoEn)} por ${s.actualizadoPor}` : ""),
    clase: "lateral-dlg", contenido: [s.clave === "negocio" ? vistaPrevia(valores) : null, formulario], acciones });
}

function pintar() {
  poner(rejilla, secciones.map((s) => h("button", { type: "button", class: "ajuste-tarjeta", dataset: { clave: s.clave } },
    icono(ICONOS[s.clave] || "ajustes"), h("strong", {}, s.titulo), h("small", {}, s.descripcion),
    h("em", {}, s.actualizadoEn ? `Cambiado ${formato.fecha(s.actualizadoEn)} por ${s.actualizadoPor}` : "Valores de fábrica"))),
  OTRAS.map((o) => h("button", { type: "button", class: "ajuste-tarjeta otra", dataset: { ir: o.vista } },
    icono(o.icono), h("strong", {}, o.titulo), h("small", {}, o.texto), h("em", {}, "Abrir →"))));
}

async function cargar() {
  poner(rejilla, cargando());
  secciones = await api.get("/api/ajustes");
  pintar();
}

export async function montar(seccion) {
  rejilla = h("div", { class: "ajustes-rejilla" });
  rejilla.addEventListener("click", (ev) => {
    const b = ev.target.closest("[data-clave]");
    if (b) abrirSeccion(secciones.find((s) => s.clave === b.dataset.clave));
    const ir = ev.target.closest("[data-ir]");
    if (ir) document.dispatchEvent(new CustomEvent("ir-a", { detail: ir.dataset.ir }));
  });
  poner(seccion, h("div", { class: "pagina" },
    cabeceraPagina("Ajustes", "Configurá todo el negocio desde aquí. Solo el administrador entra; cada cambio queda en la bitácora.",
      boton("Ver bitácora de cambios", "btn-borde", () => document.dispatchEvent(new CustomEvent("ir-a", { detail: "bitacora" })), "escudo")), rejilla));
}

export async function mostrar() {
  await cargar();
}
