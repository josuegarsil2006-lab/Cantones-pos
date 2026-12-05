// cobro.js — Cobro de una sola pantalla: el total grande arriba, el método, cuánto paga el cliente y el vuelto al instante.
// Clave única por cobro: un doble toque o un corte de red nunca cobra dos veces.
"use strict";
import { h, poner, icono, cordobas, avisar } from "./dom.js";
import { api } from "./api.js";
import { estado, avisarCambio, volverAPestana } from "./estado.js";
import { imprimirFactura, imprimirHojaEntrega, imprimirPrefactura } from "./imprimir.js";

const METODOS = [
  { id: "EfectivoCordobas", nombre: "Efectivo C$", icono: "efectivo" },
  { id: "EfectivoDolares", nombre: "Efectivo US$", icono: "dolar" },
  { id: "Transferencia", nombre: "Transferencia", icono: "banco" },
  { id: "Tarjeta", nombre: "Tarjeta", icono: "tarjeta" },
];
const NOMBRES = Object.fromEntries(METODOS.map((m) => [m.id, m.nombre]));
const EFECTIVO = new Set(["EfectivoCordobas", "EfectivoDolares"]);
const SUMAS = { EfectivoCordobas: [20, 50, 100, 200, 500, 1000], EfectivoDolares: [1, 5, 10, 20, 50, 100] };

let c = null; // estado del cobro abierto

const dlg = () => document.getElementById("dlg-cobro");
const redondear = (n) => Math.round(n * 100) / 100;
const tasa = () => Number(estado.negocio.tipoCambioDolar) || 36.6;
const monto = () => (Number.isFinite(Number(c.entrada)) ? Number(c.entrada) : 0);
const cubierto = () => redondear(c.pagos.reduce((t, p) => t + p.aplicado, 0));
const restante = () => redondear(c.pedido.total - cubierto());
const efectivo = () => EFECTIVO.has(c.metodo);

function aplicadoActual() {
  if (c.metodo === "EfectivoCordobas") return monto();
  if (c.metodo === "EfectivoDolares") return redondear(monto() * tasa());
  return c.entrada ? monto() : restante();
}

function datosBancariosListos() {
  return c.metodo !== "Transferencia" || (c.banco && c.referencia.trim().length >= 4);
}

function esValido() {
  if (c.pendiente) return c.nombrePendiente.trim().length >= 2;
  if (!datosBancariosListos()) return false;
  const r = restante();
  if (efectivo()) return monto() > 0 && aplicadoActual() >= r;
  return Math.abs(aplicadoActual() - r) < 0.005;
}

/** Pago parcial para combinar con otro método (pago mixto). */
function sePuedeAgregar() {
  if (c.pendiente || !estado.negocio.permitirPagosMixtos || c.pagos.length >= 3 || !datosBancariosListos()) return false;
  const a = aplicadoActual();
  return a > 0 && a < restante();
}

// ---------- Pintado ----------

function cabecera() {
  const p = c.pedido;
  const cerrar = h("button", { type: "button", class: "cerrar", "aria-label": "Cerrar cobro" }, "×");
  cerrar.addEventListener("click", () => dlg().close());
  return h("header", { class: "cobro2-cab" },
    h("div", { class: "cobro2-quien" }, h("small", { id: "cobro-titulo" }, "Cobrar " + p.titulo + (p.nombreCliente ? " · " + p.nombreCliente : "")), cerrar),
    h("div", { class: "cobro2-total" }, h("small", {}, c.pagos.length ? "Falta cobrar" : "Total a cobrar"),
      h("strong", { id: "cobro-total" }, cordobas(restante())),
      h("span", { class: "cobro2-dolares" }, "≈ US$ " + (restante() / tasa()).toFixed(2) + " · tasa " + tasa().toFixed(2))));
}

function metodos() {
  const fila = h("div", { class: "cobro2-metodos", role: "group", "aria-label": "Método de pago" },
    METODOS.filter((m) => m.id !== "EfectivoDolares" || estado.negocio.aceptarDolares !== false).map((m) =>
      h("button", { type: "button", dataset: { metodo: m.id }, "aria-pressed": String(c.metodo === m.id && !c.pendiente) }, icono(m.icono), h("span", {}, m.nombre))));
  fila.addEventListener("click", (ev) => {
    const b = ev.target.closest("[data-metodo]");
    if (b) elegirMetodo(b.dataset.metodo);
  });
  return fila;
}

function entradaMonto(etiqueta, prefijo) {
  const campo = h("input", { class: "cobro2-monto", id: "cobro-entrada", type: "text", inputmode: "decimal", autocomplete: "off", placeholder: "0", "aria-label": etiqueta });
  campo.value = c.entrada;
  campo.addEventListener("input", () => {
    const limpio = campo.value.replace(",", ".").replace(/[^0-9.]/g, "").replace(/^(\d*\.\d{0,2}).*$/, "$1");
    if (limpio !== campo.value) campo.value = limpio;
    c.entrada = limpio;
    actualizar();
  });
  return h("div", { class: "cobro2-campo" }, h("label", { for: "cobro-entrada" }, etiqueta), h("div", { class: "cobro2-linea" }, h("span", {}, prefijo), campo));
}

function panelEfectivo() {
  const dolares = c.metodo === "EfectivoDolares";
  const sumas = SUMAS[c.metodo].map((v) => h("button", { type: "button", class: "suma", dataset: { suma: v } }, "+" + v));
  const exacto = h("button", { type: "button", class: "suma exacto", dataset: { exacto: "1" } }, dolares ? "Exacto US$" : "Exacto");
  const limpiar = h("button", { type: "button", class: "suma limpiar", dataset: { limpiar: "1" } }, "Limpiar");
  const fila = h("div", { class: "cobro2-sumas" }, sumas, exacto, limpiar);
  fila.addEventListener("click", (ev) => {
    const b = ev.target.closest("button");
    if (!b) return;
    if (b.dataset.suma) c.entrada = String(redondear(monto() + Number(b.dataset.suma)));
    else if (b.dataset.exacto) c.entrada = dolares ? String(Math.ceil(restante() / tasa())) : String(restante());
    else c.entrada = "";
    document.getElementById("cobro-entrada").value = c.entrada;
    actualizar();
  });
  return [entradaMonto(dolares ? "El cliente paga con (dólares)" : "El cliente paga con", dolares ? "US$" : "C$"), fila,
    h("div", { class: "cobro2-vuelto", id: "cobro-vuelto" })];
}

function panelTransferencia() {
  const bancos = h("div", { class: "cobro2-bancos", role: "group", "aria-label": "Banco" }, (estado.negocio.bancos || []).map((b) =>
    h("button", { type: "button", class: "chip", dataset: { banco: b }, "aria-pressed": String(c.banco === b) }, b)));
  bancos.addEventListener("click", (ev) => {
    const b = ev.target.closest("[data-banco]");
    if (!b) return;
    c.banco = b.dataset.banco;
    for (const x of bancos.children) x.setAttribute("aria-pressed", String(x === b));
    actualizar();
  });
  const ref = h("input", { class: "entrada", id: "cobro-ref", maxlength: 40, autocomplete: "off", inputmode: "numeric", placeholder: "Mínimo 4 caracteres" });
  ref.value = c.referencia;
  ref.addEventListener("input", () => { c.referencia = ref.value; actualizar(); });
  return [h("div", { class: "campo" }, h("label", {}, "Banco"), bancos), h("div", { class: "campo" }, h("label", { for: "cobro-ref" }, "Número de referencia"), ref),
    h("p", { class: "texto-suave" }, "Revisá en el teléfono del negocio que la transferencia entró antes de cobrar.")];
}

function panelTarjeta() {
  const ref = h("input", { class: "entrada", id: "cobro-ref", maxlength: 40, autocomplete: "off", inputmode: "numeric", placeholder: "Opcional" });
  ref.value = c.referencia;
  ref.addEventListener("input", () => { c.referencia = ref.value; });
  return [h("div", { class: "campo" }, h("label", { for: "cobro-ref" }, "Número de voucher"), ref),
    h("p", { class: "texto-suave" }, "Pasá la tarjeta en el POS del banco y luego cobrá.")];
}

function panelPendiente() {
  const nombre = h("input", { class: "entrada", id: "cobro-nombre", maxlength: 80, autocomplete: "off", placeholder: "¿Quién va a pagar después?" });
  nombre.value = c.nombrePendiente;
  nombre.addEventListener("input", () => { c.nombrePendiente = nombre.value; actualizar(); });
  return [h("div", { class: "campo" }, h("label", { for: "cobro-nombre" }, "Nombre de quien debe"), nombre),
    h("p", { class: "texto-suave" }, "La cuenta queda en Fiados. No entra plata a la caja hasta que la cobren.")];
}

function opciones() {
  const pend = h("input", { type: "checkbox", id: "cobro-pend" });
  pend.checked = c.pendiente;
  pend.addEventListener("change", () => { c.pendiente = pend.checked; pintar(); });
  const sin = h("input", { type: "checkbox", id: "cobro-sin" });
  sin.checked = c.sinImprimir;
  sin.addEventListener("change", () => { c.sinImprimir = sin.checked; });
  return h("div", { class: "cobro2-opciones" },
    h("label", { class: "opcion" }, pend, h("span", {}, h("strong", {}, "Marcar como pendiente de pago"), h("small", {}, "Se cobra después, en Fiados"))),
    h("label", { class: "opcion" }, sin, h("span", {}, h("strong", {}, "No imprimir factura"), h("small", {}, "Igual se cobra; no sale papel"))));
}

function resumenCuenta() {
  const p = c.pedido;
  return h("aside", { class: "cobro2-resumen", "aria-label": "Platos de la cuenta" },
    h("h3", {}, "La cuenta"),
    h("ul", {}, p.items.map((i) => h("li", {}, h("span", {}, i.cantidad + " × " + i.nombre), h("span", {}, cordobas(i.subtotal)))),
      p.montoDescuento ? h("li", { class: "descuento" }, h("span", {}, "Descuento"), h("span", {}, "− " + cordobas(p.montoDescuento))) : null,
      p.costoEnvio ? h("li", {}, h("span", {}, "Envío"), h("span", {}, cordobas(p.costoEnvio))) : null),
    c.pagos.length ? h("div", { class: "cobro2-pagados" }, c.pagos.map((pago, i) => {
      const quitar = h("button", { type: "button", class: "enlace" }, "Quitar");
      quitar.addEventListener("click", () => { c.pagos.splice(i, 1); pintar(); });
      return h("div", {}, h("span", {}, `${NOMBRES[pago.metodo]} · ${cordobas(pago.aplicado)}`), quitar);
    })) : null);
}

function pie() {
  const agregar = h("button", { type: "button", class: "btn btn-borde", id: "cobro-agregar" }, "+ Guardar este pago y combinar con otro");
  agregar.addEventListener("click", agregarPago);
  const confirmar = h("button", { type: "button", class: "btn btn-miel btn-grande cobro2-cobrar", id: "cobro-confirmar" }, "Cobrar");
  confirmar.addEventListener("click", cobrar);
  const pre = h("button", { type: "button", class: "btn btn-borde", id: "cobro-prefactura" }, icono("imprimir"), "Prefactura");
  pre.addEventListener("click", () => imprimirPrefactura(c.pedido.id).catch((e) => avisar(e.message, "error")));
  return h("footer", { class: "cobro2-pie" }, pre, agregar, confirmar);
}

function pintar() {
  let panel;
  if (c.pendiente) panel = panelPendiente();
  else if (c.metodo === "Transferencia") panel = panelTransferencia();
  else if (c.metodo === "Tarjeta") panel = panelTarjeta();
  else panel = panelEfectivo();
  poner(dlg(), h("div", { class: "cobro2" }, cabecera(),
    h("div", { class: "cobro2-cuerpo" }, h("section", { class: "cobro2-pago" }, metodos(), panel, opciones()), resumenCuenta()), pie()));
  actualizar();
  setTimeout(() => dlg().querySelector("#cobro-entrada, #cobro-nombre, #cobro-ref")?.focus(), 30);
}

function actualizar() {
  const vuelto = document.getElementById("cobro-vuelto");
  if (vuelto) {
    const dif = redondear(aplicadoActual() - restante());
    const hayMonto = monto() > 0;
    vuelto.className = "cobro2-vuelto " + (!hayMonto ? "espera" : dif < 0 ? "falta" : "ok");
    poner(vuelto, h("small", {}, !hayMonto ? "Vuelto" : dif < 0 ? "Falta" : dif === 0 ? "Pago exacto" : "Vuelto"),
      h("strong", {}, hayMonto ? cordobas(Math.abs(dif)) : "C$ 0.00"));
  }
  const boton = document.getElementById("cobro-confirmar");
  const ok = esValido();
  boton.disabled = !ok || c.enviando;
  boton.textContent = c.pendiente ? "Dejar pendiente" : ok ? "Cobrar " + cordobas(c.pedido.total) : "Cobrar";
  document.getElementById("cobro-agregar").hidden = !sePuedeAgregar();
}

// ---------- Acciones ----------

function elegirMetodo(metodo) {
  c.metodo = metodo;
  c.pendiente = false;
  c.entrada = "";
  c.referencia = "";
  pintar();
}

function solicitudActual() {
  const aplicado = redondear(Math.min(aplicadoActual(), restante()));
  return {
    metodo: c.metodo,
    montoRecibido: c.metodo === "EfectivoCordobas" ? monto() : efectivo() ? null : aplicado,
    montoDolares: c.metodo === "EfectivoDolares" ? monto() : null,
    banco: c.metodo === "Transferencia" ? c.banco : null,
    referencia: c.referencia.trim() || null,
    aplicado,
  };
}

function agregarPago() {
  if (!sePuedeAgregar()) return;
  c.pagos.push(solicitudActual());
  c.entrada = "";
  c.referencia = "";
  pintar();
}

async function cobrar() {
  if (!esValido() || c.enviando) return;
  c.enviando = true;
  actualizar();
  const cuerpo = c.pendiente
    ? { pendiente: true, nombreCliente: c.nombrePendiente.trim(), claveIdempotencia: c.clave }
    : { pagos: [...c.pagos, solicitudActual()].map(({ aplicado, ...resto }) => resto), claveIdempotencia: c.clave };
  try {
    terminar(await api.post("/api/pedidos/" + c.pedido.id + "/cobrar", cuerpo));
  } catch (e) {
    avisar(e.message, "error");
    c.enviando = false;
    actualizar();
  }
}

function mensaje(r, nombre) {
  const numero = "Factura " + String(r.facturaId).padStart(5, "0");
  if (r.pendiente) return `${numero} quedó pendiente: ${nombre}. Se cobra en Fiados.`;
  return r.cambio > 0 ? `${numero} cobrada · Vuelto: ${cordobas(r.cambio)}` : `${numero} cobrada.`;
}

/** Sin pantalla de "Cobrado": se cierra, avisa el vuelto y la caja queda lista para la siguiente venta. */
function terminar(r) {
  const { pedido, sinImprimir, nombrePendiente } = c;
  if (estado.pedido && estado.pedido.id === pedido.id) estado.pedido = null;
  volverAPestana();
  avisarCambio();
  dlg().close();
  avisar(mensaje(r, nombrePendiente), "exito", r.cambio > 0 ? 9000 : 3600);
  if (r.yaEstabaCobrado) return; // ya se había cobrado e impreso: nunca se imprime otra vez
  if (sinImprimir || estado.negocio.imprimirFactura === false) {
    if (sinImprimir && r.abrirGaveta) avisar("No se imprimió. Abrí la caja a mano para guardar el efectivo.", "", 5000);
    return;
  }
  (async () => {
    await imprimirFactura(r.facturaId);
    if (pedido.tipo === "Delivery" && estado.negocio.hojaEntrega !== false) await imprimirHojaEntrega(r.facturaId);
  })().catch(() => avisar("No se pudo imprimir. Reimprimila desde Facturas.", "error"));
}

export function abrirCobro(pedido) {
  if (!pedido || !pedido.items.length) return;
  if (pedido.tipo === "Delivery" && !pedido.entrega) {
    avisar("Primero agregá los datos de entrega (teléfono y dirección).", "error");
    return;
  }
  const clave = (crypto.randomUUID ? crypto.randomUUID() : String(Date.now()) + "-" + Math.random().toString(16).slice(2)).replace(/[^a-zA-Z0-9-]/g, "");
  c = { pedido, metodo: "EfectivoCordobas", entrada: "", banco: "", referencia: "", enviando: false, pagos: [], clave,
    pendiente: false, nombrePendiente: pedido.nombreCliente || "", sinImprimir: false };
  pintar();
  dlg().showModal();
}

function teclaEnter(ev) {
  if (!c || ev.key !== "Enter" || ev.target.matches("button, textarea")) return;
  ev.preventDefault();
  if (esValido()) cobrar();
}

export function conectarCobro() {
  dlg().addEventListener("keydown", teclaEnter);
  dlg().addEventListener("close", () => { c = null; });
}
