// vistas/mandados.js — Morosos y mandados (como el sistema anterior): "Juan el mandado debe C$ 300".
// Anotar deuda, sumar, recibir abonos o marcar que pagó todo. Cada cambio pide el PIN de gerencia y queda en la bitácora.
"use strict";
import { h, poner, cordobas, formato, avisar } from "../dom.js";
import { api } from "../api.js";
import { cabeceraPagina, cargando, vacio, alServidor, boton, dialogo, campo, entrada, interruptor } from "../ui.js";
import { cifra, pasarPuertaDeGerencia } from "./comun.js";

let ses = null;
let cuerpo = null;
let verPagados = null;
let buscar = null;
let datos = { mandados: [], totalDebido: 0, personas: 0 };

function formularioMonto({ titulo, subtitulo, conNombre = false, boton: textoBoton, ruta, monto = "" }) {
  const nombre = entrada({ maxlength: 80, placeholder: "Ej.: Juan el mandado" });
  const valor = entrada({ type: "number", min: 0, step: "any", inputmode: "decimal", placeholder: "0.00" }, monto);
  const nota = entrada({ maxlength: 200, placeholder: "Opcional: qué se llevó o por qué" });
  dialogo({ titulo, subtitulo, contenido: [h("div", { class: "formulario" },
    conNombre ? h("div", { class: "completo" }, campo("Nombre de la persona", nombre)) : null,
    campo("Monto (C$)", valor), campo("Nota", nota))],
  acciones: [{ texto: "Cancelar" }, { texto: textoBoton, clase: "btn-miel", accion: async () => {
    await api.post(ruta, { nombre: nombre.value.trim() || null, monto: Number(valor.value), nota: nota.value.trim() || null });
    avisar("Listo, quedó anotado.", "exito");
    await cargar();
  } }] });
  setTimeout(() => (conNombre ? nombre : valor).focus(), 60);
}

function historial(m) {
  return h("details", { class: "historial" }, h("summary", {}, `Ver movimientos (${m.movimientos.length})`),
    h("ul", {}, m.movimientos.map((x) => h("li", { class: x.tipo === "Abonó" ? "abono" : "cargo" },
      h("span", {}, h("strong", {}, `${x.tipo} ${cordobas(x.monto)}`), h("small", {}, [formato.fechaHora(x.fecha), x.nota, "autorizó " + x.usuario].filter(Boolean).join(" · ")))))));
}

function tarjetaPersona(m) {
  const acciones = m.pagado ? h("span", { class: "etiqueta verde" }, "Pagó todo " + (m.fechaPago ? formato.fecha(m.fechaPago) : "")) : h("div", { class: "botones-fila" },
    boton("Sumar", "btn-borde btn-chico", () => formularioMonto({ titulo: `Sumar a ${m.nombre}`, subtitulo: `Ahora debe ${cordobas(m.saldo)}.`, boton: "Sumar a la deuda", ruta: `/api/mandados/${m.id}/sumar` }), "mas"),
    boton("Abonó", "btn-borde btn-chico", () => formularioMonto({ titulo: `Abono de ${m.nombre}`, subtitulo: `Debe ${cordobas(m.saldo)}.`, boton: "Registrar abono", ruta: `/api/mandados/${m.id}/abonar` }), "efectivo"),
    boton("Pagó todo", "btn-miel btn-chico", async () => {
      await api.post(`/api/mandados/${m.id}/pagar`, {});
      avisar(`${m.nombre} quedó en cero.`, "exito");
      await cargar();
    }, "check"));
  return h("article", { class: "persona" + (m.pagado ? " pagado" : "") },
    h("div", { class: "persona-cab" }, h("span", { class: "avatar" }, m.nombre.trim().charAt(0).toUpperCase()),
      h("div", {}, h("strong", {}, m.nombre), h("small", {}, `Desde ${formato.fecha(m.fecha)}${m.nota ? " · " + m.nota : ""}`)),
      h("b", { class: "saldo" }, m.pagado ? cordobas(0) : cordobas(m.saldo))),
    acciones, m.movimientos.length ? historial(m) : null);
}

function pintar() {
  const t = (buscar.value || "").trim().toLowerCase();
  const lista = t ? datos.mandados.filter((m) => m.nombre.toLowerCase().includes(t)) : datos.mandados;
  poner(cuerpo,
    h("div", { class: "kpis tres" },
      cifra("Le deben al negocio", cordobas(datos.totalDebido), "Suma de todos los saldos", { destacado: true, nombreIcono: "alerta" }),
      cifra("Morosos", formato.numero(datos.personas), datos.personas === 1 ? "persona debe" : "personas deben", { nombreIcono: "usuarios" }),
      cifra("Promedio", cordobas(datos.personas ? datos.totalDebido / datos.personas : 0), "por persona", { nombreIcono: "grafico" })),
    lista.length ? h("div", { class: "personas" }, lista.map(tarjetaPersona)) : vacio(t ? "Nadie con ese nombre." : "Nadie debe. Cuando alguien quede debiendo, tocá «Anotar deuda».", "check"));
}

async function cargar() {
  try {
    datos = await api.get("/api/mandados", { todos: verPagados.input.checked ? "true" : "" });
    pintar();
  } catch (e) {
    poner(cuerpo, vacio(e.message, "escudo"));
  }
}

export async function montar(seccion, sesion) {
  ses = sesion;
  buscar = h("input", { type: "search", class: "entrada", placeholder: "Buscar persona…", "aria-label": "Buscar persona" });
  buscar.addEventListener("input", pintar);
  verPagados = interruptor("Ver también los que ya pagaron", false);
  verPagados.input.addEventListener("change", cargar);
  cuerpo = h("div", { class: "pila" }, cargando());
  poner(seccion, h("div", { class: "pagina" },
    cabeceraPagina("Morosos y mandados", "Quién le debe al negocio. Cada cambio pide el PIN de gerencia.", buscar,
      boton("Anotar deuda", "btn-miel", () => formularioMonto({ titulo: "Anotar deuda", subtitulo: "Si la persona ya debe, se le suma.", conNombre: true, boton: "Anotar", ruta: "/api/mandados" }), "mas")),
    h("div", { class: "barra-opciones" }, verPagados.nodo), cuerpo));
  alServidor(seccion, ["mandados"], cargar);
}

export async function mostrar() {
  if (!(await pasarPuertaDeGerencia(ses))) {
    avisar("Se necesita el PIN de gerencia para abrir esta sección.", "error");
    document.dispatchEvent(new CustomEvent("ir-a", { detail: "ventas" }));
    return;
  }
  await cargar();
}
