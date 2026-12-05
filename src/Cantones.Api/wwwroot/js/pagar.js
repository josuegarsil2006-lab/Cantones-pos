// pagar.js — Diálogo corto para recibir un pago (se usa al cobrar un fiado).
// Efectivo viene marcado con el monto exacto: Enter cobra. Devuelve la lista de pagos para el servidor o null.
"use strict";
import { h, poner, cordobas, formato, icono } from "./dom.js";
import { dialogo, campo, entrada, selector } from "./ui.js";

const METODOS = [
  ["EfectivoCordobas", "Efectivo C$", "efectivo"], ["EfectivoDolares", "Dólares", "dolar"],
  ["Transferencia", "Transferencia", "banco"], ["Tarjeta", "Tarjeta", "tarjeta"],
];

function redondear(n) {
  return Math.round((Number(n) || 0) * 100) / 100;
}

/** negocio = { tipoCambioDolar, bancos }. Resuelve con [{ metodo, montoRecibido, montoDolares, banco, referencia }] o null. */
export function pedirPago({ titulo, subtitulo = "", total, negocio }) {
  return new Promise((resolver) => {
    let resultado = null;
    const estado = { metodo: "EfectivoCordobas" };
    const metodos = h("div", { class: "metodos-pago", role: "radiogroup", "aria-label": "Forma de pago" }, METODOS.map(([m, t, i]) =>
      h("button", { type: "button", role: "radio", "aria-checked": String(m === estado.metodo), dataset: { metodo: m } }, icono(i), t)));
    const detalle = h("div", { class: "detalle-pago" });
    const recibido = entrada({ type: "number", min: 0, step: "any", inputmode: "decimal" }, total.toFixed(2));
    const dolares = entrada({ type: "number", min: 0, step: "any", inputmode: "decimal" }, Math.ceil(total / negocio.tipoCambioDolar));
    const banco = selector(negocio.bancos.map((b) => [b, b]));
    const referencia = entrada({ maxlength: 40, placeholder: "Número de referencia" });
    const vuelto = h("p", { class: "vuelto", "aria-live": "polite" });
    const pintarVuelto = () => {
      const r = estado.metodo === "EfectivoDolares" ? redondear(Number(dolares.value) * negocio.tipoCambioDolar) : Number(recibido.value);
      const v = redondear(r - total);
      vuelto.textContent = v >= 0 ? `Vuelto: ${cordobas(v)}` : `Faltan ${cordobas(-v)}`;
      vuelto.classList.toggle("falta", v < 0);
    };
    const pintarDetalle = () => {
      const m = estado.metodo;
      if (m === "EfectivoCordobas") poner(detalle, campo("Recibido (C$)", recibido), atajos(total, recibido, pintarVuelto), vuelto);
      else if (m === "EfectivoDolares") poner(detalle, campo(`Recibido en dólares (US$ 1 = C$ ${negocio.tipoCambioDolar})`, dolares), vuelto);
      else if (m === "Transferencia") poner(detalle, h("div", { class: "formulario" }, campo("Banco", banco), campo("Referencia", referencia)));
      else poner(detalle, h("p", { class: "texto-suave" }, "Pasá la tarjeta en el datáfono por " + cordobas(total) + "."));
      pintarVuelto();
    };
    metodos.addEventListener("click", (ev) => {
      const b = ev.target.closest("[data-metodo]");
      if (!b) return;
      estado.metodo = b.dataset.metodo;
      for (const x of metodos.children) x.setAttribute("aria-checked", String(x === b));
      pintarDetalle();
    });
    for (const i of [recibido, dolares]) i.addEventListener("input", pintarVuelto);
    pintarDetalle();
    const leer = () => {
      const m = estado.metodo;
      if (m === "EfectivoCordobas") return [{ metodo: m, montoRecibido: Number(recibido.value) }];
      if (m === "EfectivoDolares") return [{ metodo: m, montoDolares: Number(dolares.value) }];
      if (m === "Transferencia") return [{ metodo: m, banco: banco.value, referencia: referencia.value.trim() }];
      return [{ metodo: m }];
    };
    const d = dialogo({ titulo, subtitulo, clase: "dialogo-pago", alCerrar: () => resolver(resultado), contenido: [
      h("div", { class: "total-pago" }, h("span", {}, "Total a cobrar"), h("strong", {}, cordobas(total))), metodos, detalle],
    acciones: [{ texto: "Cancelar" }, { texto: "Cobrar " + cordobas(total), clase: "btn-miel btn-grande", accion: () => { resultado = leer(); } }] });
    d.addEventListener("keydown", (ev) => {
      if (ev.key !== "Enter" || ev.target.closest(".dialogo-pie, .dialogo-cab")) return;
      ev.preventDefault();
      d.querySelector(".dialogo-pie .btn-miel")?.click();
    });
    setTimeout(() => { recibido.focus(); recibido.select(); }, 60);
  });
}

function atajos(total, recibido, alCambiar) {
  const montos = [total, ...[100, 200, 500, 1000].filter((b) => b > total)].slice(0, 4);
  const cont = h("div", { class: "chips" }, montos.map((m, i) => h("button", { type: "button", class: "chip", dataset: { m } }, i === 0 ? "Exacto" : formato.numero(m))));
  cont.addEventListener("click", (ev) => {
    const b = ev.target.closest("[data-m]");
    if (!b) return;
    recibido.value = Number(b.dataset.m).toFixed(2);
    alCambiar();
    recibido.focus();
  });
  return cont;
}
