// ventas.js — Catálogo con fotos y tamaños, y la cuenta de la orden actual con todas sus acciones.
"use strict";
import { h, poner, icono, cordobas, avisar, duracion } from "./dom.js";
import { api } from "./api.js";
import { estado, avisarCambio, fotoDe, ilustracionDe, NOMBRE_TIPO, enCola, elegirPestana, volverAPestana } from "./estado.js";
import { pintarMapa, conectarMapa, TITULO_MAPA } from "./mapa.js";
import { abrirCliente, abrirNota } from "./dialogos.js";
import { confirmar, pedirTexto } from "./ui.js";
import { imprimirDocumento, imprimirPrefactura } from "./imprimir.js";
import { abrirCobro } from "./cobro.js";
import { masAcciones } from "./cuenta-acciones.js";

const $ = (s) => document.querySelector(s);
const normalizar = (t) => t.normalize("NFD").replace(/[̀-ͯ]/g, "").toLowerCase();
let permisos = { vender: true };

// ---------- Catálogo ----------

const TOP = "__top";

function productosVisibles() {
  const q = normalizar(estado.busqueda.trim());
  const todos = estado.menu.productos;
  if (q) return todos.filter((p) => normalizar(p.nombre + " " + p.categoria).includes(q));
  if (estado.categoria === TOP) return estado.menu.masVendidos.map((id) => estado.productosPorId.get(id)).filter(Boolean);
  return estado.categoria ? todos.filter((p) => p.categoria === estado.categoria) : todos;
}

export function pintarCategorias() {
  const cuenta = (c) => estado.menu.productos.filter((p) => p.categoria === c).length;
  const tarjeta = (valor, texto, n, tono, marca = "") => h("button", { type: "button", class: "cat-tarjeta", "aria-pressed": String(estado.categoria === valor),
    dataset: { categoria: valor, tono } }, marca ? h("span", { class: "cat-marca" }, marca) : null, h("strong", {}, texto), h("small", {}, n + (n === 1 ? " producto" : " productos")));
  const top = estado.menu.masVendidos.length;
  poner($("#categorias"), tarjeta("", "Todas", estado.menu.productos.length, "0"),
    top ? tarjeta(TOP, "Más vendido", top, "1", "★") : null,
    estado.menu.categorias.map((c, i) => tarjeta(c, c, cuenta(c), String(2 + (i % 6)))));
}

function tarjetaPlato(p) {
  return h("button", { type: "button", class: "plato", dataset: { producto: p.id }, disabled: !permisos.vender,
    "aria-label": "Agregar " + p.nombre + ", " + cordobas(p.precio) },
    h("span", { class: "plato-foto" },
      h("img", { src: fotoDe(p), alt: "", loading: "lazy", width: 240, height: 120, dataset: { respaldo: ilustracionDe(p.nombre + " " + p.categoria) } }),
      p.esOferta ? h("span", { class: "plato-sello" }, "Oferta") : null),
    h("span", { class: "plato-cuerpo" }, h("span", { class: "plato-nombre" }, p.nombre), h("span", { class: "plato-precio" }, cordobas(p.precio))));
}

export function pintarProductos() {
  const lista = productosVisibles();
  if (!lista.length) {
    poner($("#productos"), h("p", { class: "vacio" }, estado.busqueda ? "No hay productos con “" + estado.busqueda + "”." : "Esta categoría está vacía."));
    return;
  }
  poner($("#productos"), lista.map(tarjetaPlato));
}

// ---------- Pantalla: menú o cuadritos ----------

const CON_MAPA = new Set(["Mesa", "ParaLlevar", "Delivery", "Pendientes"]);
const VUELTA = { Mesa: "Mesas", ParaLlevar: "Pedidos", Delivery: "Delivery" };

/** Muestra el menú o los cuadritos según lo que se tocó abajo, y deja el título y el botón de volver en su lugar. */
export function sincronizarPantalla() {
  if (estado.modo === "menu" && !estado.pedido && CON_MAPA.has(estado.tipo)) estado.modo = "mapa";
  const enMapa = estado.modo === "mapa";
  $("#panel-menu").hidden = enMapa;
  $("#panel-mapa").hidden = !enMapa;
  $("#caja-buscar").hidden = enMapa;
  $("#titulo-panel").textContent = enMapa ? TITULO_MAPA[estado.tipo] ?? "" : estado.pedido?.titulo ?? "Venta rápida";
  const volver = !enMapa && estado.pedido && VUELTA[estado.pedido.tipo];
  $("#btn-volver-menu").hidden = !volver;
  if (volver) $("#txt-volver").textContent = VUELTA[estado.pedido.tipo];
  if (enMapa) pintarMapa().catch((e) => { if (e.estado !== 0) avisar(e.message, "error"); });
}

// ---------- Orden actual ----------

async function asegurarPedido() {
  if (estado.pedido) return estado.pedido;
  estado.pedido = await api.post("/api/pedidos", { tipo: "VentaRapida" });
  return estado.pedido;
}

async function agregarProducto(boton) {
  boton.disabled = true;
  try {
    const pedido = await asegurarPedido();
    if (!pedido) return;
    estado.pedido = await api.post("/api/pedidos/" + pedido.id + "/items", { productoId: Number(boton.dataset.producto), cantidad: 1 });
    boton.classList.add("agregado");
    setTimeout(() => boton.classList.remove("agregado"), 450);
    avisarCambio();
  } catch (e) {
    avisar(e.message, "error");
  } finally {
    boton.disabled = false;
  }
}

async function cambiarCantidad(itemId, delta) {
  const item = estado.pedido?.items.find((i) => i.id === itemId);
  if (!item) return;
  const nueva = item.cantidad + delta;
  try {
    if (nueva < item.cantidadEnviada) await quitarEnviado(item, nueva);
    else estado.pedido = await api.put("/api/pedidos/" + estado.pedido.id + "/items/" + itemId, { cantidad: nueva });
    avisarCambio();
  } catch (e) { avisar(e.message, "error"); }
}

/** Bajar un plato que ya salió a cocina: pide motivo y PIN de gerente (queda en la bitácora). */
async function quitarEnviado(item, nueva) {
  const motivo = await pedirTexto({ titulo: "Quitar plato que ya está en cocina", subtitulo: `${item.nombre}: ${item.cantidad} → ${Math.max(0, nueva)}. Necesita autorización.`,
    etiqueta: "¿Por qué se quita?", minimo: 5, boton: "Pedir autorización" });
  if (!motivo) return;
  estado.pedido = await api.post(`/api/pedidos/${estado.pedido.id}/items/${item.id}/forzar`, { cantidad: Math.max(0, nueva), motivo });
  avisar("Plato quitado con autorización.", "exito");
}

function detalleItem(i) {
  const partes = [];
  if (i.modificadores) partes.push(i.modificadores);
  if (i.nota) partes.push("Nota: " + i.nota);
  return partes.join(" · ");
}

function lineaItem(i) {
  const enCocina = i.cantidadEnviada > 0;
  return h("div", { class: "linea", dataset: { item: i.id } },
    h("div", {},
      h("strong", {}, i.nombre),
      h("small", {}, cordobas(i.precioUnitario) + " c/u" + (detalleItem(i) ? " · " + detalleItem(i) : "")),
      enCocina ? h("small", { class: "en-cocina" }, i.cantidadEnviada + " en cocina") : null,
      enCocina ? null : h("button", { type: "button", class: "nota-btn", dataset: { accion: "nota" } }, i.nota || i.modificadores ? "Editar nota" : "+ Nota")),
    h("div", { class: "stepper" },
      h("button", { type: "button", dataset: { accion: "menos" }, "aria-label": "Quitar uno de " + i.nombre }, "−"),
      h("span", { "aria-live": "polite" }, String(i.cantidad)),
      h("button", { type: "button", dataset: { accion: "mas" }, "aria-label": "Agregar uno de " + i.nombre }, "+")),
    h("span", { class: "monto" }, cordobas(i.subtotal)));
}


function cuentaVacia() {
  const texto = "Tocá un plato para agregarlo.";
  return h("div", { class: "cuenta-vacia" }, icono("cuenta"), h("p", {}, texto));
}

function pintarCabecera(p) {
  $("#cuenta-titulo").textContent = p ? p.titulo : "Cuenta";
  $("#cuenta-estado").textContent = NOMBRE_TIPO[p ? p.tipo : "VentaRapida"];
  $("#cuenta-sub").textContent = p
    ? "Atiende " + p.nombreEmpleado + " · abierta hace " + (duracion(p.minutosAbierto) || "0 min")
    : "Armá el pedido y cobralo, o mandalo a cocina y queda en Pendientes.";
  const esDelivery = (p ? p.tipo : estado.tipo) === "Delivery";
  $("#txt-cliente").textContent = p?.nombreCliente
    ? p.nombreCliente + (p.entrega ? " · " + p.entrega.telefono : "")
    : esDelivery ? "Agregar datos de entrega" : "Agregar nombre del cliente";
  $("#btn-cliente").disabled = !p;
  $("#btn-mas-cuenta").disabled = !p;
}

function pintarTotales(p) {
  const items = p ? p.items : [];
  $("#t-subtotal").textContent = cordobas(p ? p.subtotal : 0);
  $("#fila-descuento").hidden = !p || !p.montoDescuento;
  if (p?.montoDescuento) {
    $("#t-desc-texto").textContent = "Descuento" + (p.tipoDescuento === "Porcentaje" ? ` (${p.valorDescuento}%)` : "");
    $("#t-descuento").textContent = "− " + cordobas(p.montoDescuento);
  }
  $("#fila-envio").hidden = !p || !p.costoEnvio;
  $("#t-envio").textContent = cordobas(p ? p.costoEnvio : 0);
  $("#t-total").textContent = cordobas(p ? p.total : 0);
  $("#btn-cobrar").textContent = "Pagar";
  $("#btn-cobrar").disabled = !items.length || !permisos.vender;
  $("#btn-cocina").disabled = !p || !p.tienePendientesDeCocina || !permisos.vender;
  $("#btn-cancelar").disabled = !p;
  $("#btn-prefactura").disabled = !items.length;
  const platos = items.reduce((s, i) => s + i.cantidad, 0);
  $("#movil-platos").textContent = platos ? "Ver cuenta · " + platos + (platos === 1 ? " plato" : " platos") : "Ver cuenta";
  $("#movil-total").textContent = cordobas(p ? p.total : 0);
}

export function pintarCuenta() {
  const p = estado.pedido;
  pintarCabecera(p);
  poner($("#lineas"), p && p.items.length ? p.items.map(lineaItem) : cuentaVacia());
  pintarTotales(p);
  sincronizarPantalla();
  const activo = estado.modo === "mapa" ? estado.tipo : p ? p.tipo : estado.tipo;
  for (const b of document.querySelectorAll("#tipos [data-tipo]")) b.setAttribute("aria-pressed", String(b.dataset.tipo === activo));
}

// ---------- Acciones ----------

let mandando = false;

async function mandarACocina() {
  if (mandando || !estado.pedido) return;
  mandando = true;
  try {
    const comanda = await api.post("/api/pedidos/" + estado.pedido.id + "/cocina");
    estado.pedido = await api.get("/api/pedidos/" + estado.pedido.id);
    const pendiente = estado.pedido.tipo === "VentaRapida";
    estado.pedido = null;
    volverAPestana();
    avisarCambio();
    avisar(pendiente ? "Mandado a cocina. Quedó en Pendientes hasta que paguen." : "Mandado a cocina.", "exito");
    if (estado.negocio.imprimirComanda !== false) await imprimirDocumento(comanda);
  } catch (e) { avisar(e.message, "error"); } finally { mandando = false; }
}

/** Deja la orden actual (queda abierta) y empieza una en blanco. Si estaba vacía, la cancela. */
export async function soltarOrden() {
  const p = estado.pedido;
  estado.pedido = null;
  if (p && !p.items.length) {
    try { await api.post("/api/pedidos/" + p.id + "/anular", { motivo: "Cuenta vacía" }); } catch { /* ya no existe */ }
  }
  avisarCambio();
}

async function cancelarOrden() {
  const p = estado.pedido;
  if (!p.items.length) { await soltarOrden(); return; }
  const motivo = await pedirTexto({ titulo: "¿Cancelar " + p.titulo + "?", subtitulo: `Se cancelan ${cordobas(p.total)} en platos. Queda en la bitácora.`
    + (p.items.some((i) => i.cantidadEnviada > 0) ? " Tiene platos en cocina: necesita PIN de gerente." : ""), etiqueta: "Motivo", minimo: 5, boton: "Cancelar cuenta" });
  if (!motivo) return;
  try {
    await api.post("/api/pedidos/" + p.id + "/anular", { motivo });
    estado.pedido = null;
    volverAPestana();
    avisarCambio();
    avisar("Cuenta cancelada.");
  } catch (e) { avisar(e.message, "error"); }
}

async function cobrar() {
  abrirCobro(estado.pedido);
}

async function elegirTipo(tipo) {
  elegirPestana(tipo);
  if (tipo === "VentaRapida") {
    if (estado.modo === "menu" && (estado.pedido?.tipo ?? "VentaRapida") === "VentaRapida") return;
    await soltarOrden();
    estado.tipo = tipo;
    estado.modo = "menu";
  } else {
    await soltarOrden();
    estado.tipo = tipo;
    estado.modo = "mapa";
  }
  avisarCambio();
}

async function volverAlMapa() {
  const tipo = estado.pedido?.tipo ?? estado.tipo;
  await soltarOrden();
  estado.tipo = tipo;
  estado.modo = "mapa";
  avisarCambio();
}

function clicEnLineas(ev) {
  const b = ev.target.closest("[data-accion]");
  if (!b) return;
  const id = Number(b.closest("[data-item]").dataset.item);
  if (b.dataset.accion === "mas") enCola(() => cambiarCantidad(id, 1));
  else if (b.dataset.accion === "menos") enCola(() => cambiarCantidad(id, -1));
  else abrirNota(estado.pedido.items.find((i) => i.id === id));
}

export function conectarVentas(sesion) {
  permisos = { vender: sesion.tiene("CrearVentas") };
  $("#productos").addEventListener("click", (ev) => {
    const b = ev.target.closest("[data-producto]");
    if (b) enCola(() => agregarProducto(b));
  });
  $("#productos").addEventListener("error", (ev) => {
    const img = ev.target;
    if (img.tagName === "IMG" && img.dataset.respaldo && !img.src.endsWith(img.dataset.respaldo)) img.src = img.dataset.respaldo;
  }, true);
  $("#categorias").addEventListener("click", (ev) => {
    const b = ev.target.closest("[data-categoria]");
    if (!b) return;
    estado.categoria = b.dataset.categoria;
    estado.busqueda = "";
    $("#buscar").value = "";
    pintarCategorias();
    pintarProductos();
  });
  $("#buscar").addEventListener("input", (ev) => { estado.busqueda = ev.target.value; pintarProductos(); });
  conectarMapa(enCola);
  $("#btn-volver-menu").addEventListener("click", () => enCola(volverAlMapa));
  $("#tipos").addEventListener("click", (ev) => {
    const b = ev.target.closest("[data-tipo]");
    if (b) enCola(() => elegirTipo(b.dataset.tipo));
  });
  document.addEventListener("keydown", (ev) => {
    if (ev.key === "/" && !ev.target.matches("input, textarea, select") && !document.querySelector("dialog[open]") && estado.vista === "ventas") {
      ev.preventDefault();
      $("#buscar").focus();
    }
  });
  conectarCuenta();
}

function conectarCuenta() {
  $("#lineas").addEventListener("click", clicEnLineas);
  $("#btn-cliente").addEventListener("click", abrirCliente);
  $("#btn-mas-cuenta").addEventListener("click", () => masAcciones());
  $("#btn-cocina").addEventListener("click", mandarACocina);
  $("#btn-cobrar").addEventListener("click", cobrar);
  $("#btn-nueva").addEventListener("click", soltarOrden);
  $("#btn-prefactura").addEventListener("click", () => { if (estado.pedido?.items.length) imprimirPrefactura(estado.pedido.id).catch((e) => avisar(e.message, "error")); });
  $("#btn-cancelar").addEventListener("click", cancelarOrden);
  $("#barra-movil").addEventListener("click", () => $("#cuenta").classList.add("abierta"));
  $("#cerrar-hoja").addEventListener("click", () => $("#cuenta").classList.remove("abierta"));
}

export { confirmar };
