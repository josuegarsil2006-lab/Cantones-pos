// vistas/reportes.js — Reportes de cualquier período: pasteles, barras y lo más vendido.
// Todo sale de las mismas facturas: el sistema comprueba que las formas de pago sumen igual que lo vendido.
"use strict";
import { h, poner, cordobas, formato } from "../dom.js";
import { api } from "../api.js";
import { cabeceraPagina, tarjeta, tabla, cargando, vacio, boton } from "../ui.js";
import { barras, barrasH, pastel } from "../graficos.js";
import { rangoFechas, cifra, textoPeriodo } from "./comun.js";

let cuerpo = null;
let rango = null;

function cuadre(r) {
  return h("div", { class: "alerta " + (r.cuadra ? "ok" : "critico") }, h("i"),
    h("div", {}, h("strong", {}, r.cuadra ? "Los números cuadran" : "Los números no cuadran"), h("small", {}, r.mensajeCuadre)));
}

function cifras(r) {
  return h("div", { class: "kpis tres" },
    cifra("Vendido", cordobas(r.vendido), textoPeriodo(r.desde.slice(0, 10), r.hasta.slice(0, 10)), { destacado: true, nombreIcono: "grafico" }),
    cifra("Facturas", formato.numero(r.facturas), `Ticket promedio ${cordobas(r.ticketPromedio)}`, { nombreIcono: "facturas" }),
    cifra("Gastos", cordobas(r.gastos), `Queda ${cordobas(r.vendido - r.gastos)} después de gastos`, { nombreIcono: "dolar" }),
    cifra("Fiado sin cobrar", cordobas(r.pendiente), r.anuladas ? `${r.anuladas} anuladas (${cordobas(r.montoAnulado)}) no cuentan` : "Ninguna anulada", { nombreIcono: "reloj", tono: r.pendiente ? "atencion" : "" }),
    cifra("Descuentos", cordobas(r.descuentos), "dados en el período", { nombreIcono: "porcentaje" }),
    cifra("Envíos (aparte)", cordobas(r.envios), `${r.cantidadEnvios ?? 0} entregas · es del motorista, no es venta`, { nombreIcono: "delivery" }));
}

function productos(lista) {
  return tabla([
    { titulo: "Plato", valor: (p) => h("strong", {}, p.nombre) },
    { titulo: "Vendidos", valor: (p) => formato.numero(p.cantidad), clase: "der" },
    { titulo: "Dinero", valor: (p) => cordobas(p.monto), clase: "der fuerte" },
  ], lista, { vacio: "Sin ventas en este período." });
}

function pintar(r) {
  const hayVentas = r.facturas > 0;
  poner(cuerpo,
    cifras(r), hayVentas ? cuadre(r) : null,
    hayVentas ? null : vacio("No hay ventas en este período. Elegí otras fechas.", "grafico"),
    hayVentas ? h("div", { class: "pila" },
      tarjeta("Ventas por " + (r.porDia.length && r.porDia[0].etiqueta.includes(" ") ? "mes" : "día"), barras(r.porDia, { titulo: "Ventas del período", alto: 240 })),
      h("div", { class: "rejilla tres" },
        tarjeta("Cómo pagaron", pastel(r.metodos, { titulo: "Formas de pago" })),
        tarjeta("Tipo de venta", pastel(r.tipos, { titulo: "Tipo de venta" })),
        tarjeta("Por categoría", pastel(r.categorias, { titulo: "Ventas por categoría" }), h("p", { class: "nota-campo" }, "Precio de lista, antes de descuentos."))),
      h("div", { class: "rejilla dos" },
        tarjeta("Horas de más venta", barras(r.porHora, { titulo: "Ventas por hora", alto: 220 })),
        tarjeta("Ventas por empleado", barrasH(r.empleados))),
      r.envios > 0 ? h("div", { class: "rejilla dos" },
        tarjeta("Envíos por día", barras(r.enviosPorDia ?? [], { titulo: "Envíos cobrados por día", alto: 200 }), h("p", { class: "nota-campo" }, "No suma a las ventas: es dinero de los motoristas.")),
        tarjeta("Envíos por repartidor", pastel(r.enviosPorZona ?? [], { titulo: "Envíos por repartidor" }))) : null,
      tarjeta("Lo más vendido", productos(r.productos))) : null);
}

async function cargar() {
  const { desde, hasta } = rango.valor();
  poner(cuerpo, cargando());
  try {
    pintar(await api.get("/api/reportes", { desde, hasta }));
  } catch (e) {
    poner(cuerpo, vacio(e.message, "escudo"));
  }
}

export async function montar(seccion) {
  rango = rangoFechas(cargar, { inicial: "mes" });
  cuerpo = h("div", { class: "pila" }, cargando());
  poner(seccion, h("div", { class: "pagina" },
    cabeceraPagina("Reportes", "Elegí el período. Todos los gráficos salen de las mismas facturas.", boton("Imprimir", "btn-borde no-imprimir", () => window.print(), "imprimir")),
    h("div", { class: "tarjeta no-imprimir" }, rango.nodo), cuerpo));
}

export async function mostrar() {
  await cargar();
}
