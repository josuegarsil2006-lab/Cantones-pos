// vistas/red.js — Red e impresora (como el sistema anterior) más respaldo en la nube, traer el historial y diagnóstico.
"use strict";
import { h, poner, formato, avisar, icono, cordobas } from "../dom.js";
import { api } from "../api.js";
import { cabeceraPagina, tarjeta, tabla, cargando, vacio, boton, campo, entrada, selector, interruptor, etiquetaEstado, pedirTexto } from "../ui.js";
import { imprimirPrueba } from "../imprimir.js";

let ses = null;
let equipo = null;
let ajustes = {};
const paneles = {};
const PESTANAS = [["conectar", "Otra computadora", "red"], ["impresoras", "Impresoras", "imprimir"], ["nube", "Respaldo y nube", "nube"],
  ["historial", "Traer historial", "subir"], ["diagnostico", "Diagnóstico", "escudo"]];

function pestanas(alElegir) {
  const nav = h("div", { class: "pestanas grandes", role: "tablist", "aria-label": "Secciones" }, PESTANAS.map(([id, t, i], n) =>
    h("button", { type: "button", role: "tab", "aria-selected": String(n === 0), dataset: { p: id } }, icono(i), t)));
  nav.addEventListener("click", (ev) => {
    const b = ev.target.closest("[data-p]");
    if (!b) return;
    for (const x of nav.children) x.setAttribute("aria-selected", String(x === b));
    for (const [id] of PESTANAS) paneles[id].hidden = id !== b.dataset.p;
    alElegir(b.dataset.p);
  });
  return nav;
}

function pintarConectar() {
  const direcciones = equipo.direcciones.map((ip) => `http://${ip}:${equipo.puerto}`);
  poner(paneles.conectar, tarjeta("Cómo usar el sistema desde otra computadora o teléfono",
    h("ol", { class: "pasos-numerados" },
      h("li", {}, "Las dos computadoras tienen que estar en la misma red (el mismo router o switch)."),
      h("li", {}, "Esta computadora (la de la caja) tiene que estar encendida con el programa abierto."),
      h("li", {}, "En la otra computadora o en el teléfono, abrí Chrome o Edge y escribí esta dirección:")),
    direcciones.length ? h("div", { class: "direcciones" }, direcciones.map((d) => h("div", { class: "direccion" }, h("code", {}, d),
      boton("Copiar", "btn-borde btn-chico", async () => { await navigator.clipboard.writeText(d); avisar("Dirección copiada.", "exito"); })))) :
      vacio("No se encontró ninguna red conectada en esta computadora.", "red"),
    h("p", { class: "nota-campo" }, "Cada persona entra con su propio usuario. Lo que se vende en una pantalla aparece en las demás al instante.")));
}

function opcionesImpresora(actual) {
  const lista = [...new Set([...(equipo.impresoras || []), actual].filter(Boolean))];
  return [["", "Ninguna / la que elija Windows"], ...lista.map((n) => [n, n])];
}

function pintarImpresoras() {
  const f = ajustes.factura;
  const caja = selector(opcionesImpresora(f.impresoraCaja), f.impresoraCaja);
  const cocina = selector(opcionesImpresora(f.impresoraCocina), f.impresoraCocina);
  const gaveta = selector([["", "La misma de facturas"], ...opcionesImpresora(f.impresoraGaveta).slice(1)], f.impresoraGaveta);
  const manual = entrada({ maxlength: 200, placeholder: "Ej.: CAJA, POS-80, BTSPOS" });
  const opciones = [["imprimirAlCobrar", "Imprimir la factura al cobrar (en la venta se puede marcar «No imprimir»)"], ["imprimirComandaAlEnviar", "Imprimir la comanda al mandar a cocina"],
    ["hojaDeEntregaEnDelivery", "Imprimir la hoja de entrega en los delivery"], ["mostrarLogo", "Logo en la factura"], ["mostrarRuc", "RUC en la factura"],
    ["mostrarCajero", "«Le atendió» en la factura"], ["marcarCopiaEnReimpresion", "Marcar las reimpresiones como COPIA"]].map(([k, t]) => [k, interruptor(t, f[k])]);
  poner(paneles.impresoras, h("div", { class: "rejilla dos" },
    tarjeta("Dónde sale cada papel",
      equipo.impresoras.length ? null : h("p", { class: "alerta advertencia" }, h("i"), h("span", {}, "No se pudo leer la lista de impresoras de Windows. Escribí el nombre abajo.")),
      h("div", { class: "formulario una" }, campo("Factura del cliente (caja)", caja), campo("Comanda de cocina", cocina), campo("Gaveta del dinero conectada a", gaveta),
        campo("¿No sale en la lista? Escribí el nombre (como aparece en Windows)", manual, "Se pone como impresora de caja.")),
      h("div", { class: "acciones-fila" },
        boton("Guardar", "btn-miel", async () => {
          const datos = { ...f, impresoraCaja: manual.value.trim() || caja.value, impresoraCocina: cocina.value, impresoraGaveta: gaveta.value,
            ...Object.fromEntries(opciones.map(([k, i]) => [k, i.input.checked])) };
          await api.put("/api/ajustes/factura", datos);
          avisar("Impresoras guardadas.", "exito");
          await cargarDatos();
          pintarImpresoras();
        }, "check"),
        boton("Imprimir prueba", "btn-borde", () => imprimirPrueba(equipo.negocio || "Cantones Mis Delicias", caja.value), "imprimir"))),
    tarjeta("Qué se imprime", h("div", { class: "lista-interruptores" }, opciones.map(([, i]) => i.nodo)),
      h("p", { class: "nota-campo" }, "Las impresoras que ya estaban configuradas en el sistema anterior se traen tal cual."))));
}

async function pintarNube() {
  const r = ajustes.respaldos;
  const carpeta = entrada({ maxlength: 260, placeholder: "Ej.: G:\\Mi unidad\\Respaldos Cantones" }, r.carpetaExterna);
  const auto = interruptor("Respaldo automático", r.automatico);
  const horas = entrada({ type: "number", min: 1, max: 168, step: 1 }, r.cadaHoras);
  const sugeridas = equipo.nubeSugerida.length ? h("div", { class: "chips" }, h("span", { class: "nota-campo" }, "Encontradas en esta computadora:"),
    equipo.nubeSugerida.map((s) => { const b = h("button", { type: "button", class: "chip" }, s); b.addEventListener("click", () => { carpeta.value = s; }); return b; })) : null;
  const lista = h("div", {}, cargando());
  poner(paneles.nube, h("div", { class: "rejilla dos" },
    tarjeta("Copia en la nube (Google Drive)",
      h("p", {}, "Cada respaldo se copia también a esta carpeta. Si es la carpeta de Google Drive para escritorio, se sube sola a la nube y queda guardada aunque se dañe la computadora."),
      campo("Carpeta de Google Drive", carpeta), sugeridas, h("div", { class: "formulario" }, auto.nodo, campo("Cada cuántas horas", horas)),
      h("div", { class: "acciones-fila" },
        boton("Guardar", "btn-miel", async () => {
          await api.put("/api/ajustes/respaldos", { ...r, carpetaExterna: carpeta.value.trim(), automatico: auto.input.checked, cadaHoras: Number(horas.value || 6) });
          avisar("Guardado. El próximo respaldo también va a la nube.", "exito");
          await cargarDatos();
        }, "check"),
        boton("Respaldar ahora", "btn-borde", async () => {
          const x = await api.post("/api/sistema/respaldos");
          avisar(`Respaldo listo: ${x.archivo}${r.carpetaExterna ? " (copiado a la nube)" : ""}`, "exito");
          await cargarRespaldos(lista);
        }, "respaldo"))),
    tarjeta("Respaldos guardados", lista)));
  await cargarRespaldos(lista);
}

async function cargarRespaldos(cont) {
  const r = await api.get("/api/sistema/respaldos");
  poner(cont, h("p", { class: "nota-campo" }, "En esta computadora: " + r.carpeta), tabla([
    { titulo: "Fecha", valor: (x) => h("strong", {}, formato.fechaHora(x.fecha)) },
    { titulo: "Tamaño", valor: (x) => formato.bytes(x.bytes), clase: "ocultar-movil" },
    { titulo: "Estado", valor: (x) => (x.verificado ? etiquetaEstado("Verificado", "verde") : etiquetaEstado("Sin huella", "ambar")) },
    { titulo: "", clase: "der", valor: (x) => r.soportaRestaurar && ses.tiene("RestaurarRespaldos") ? boton("Restaurar", "btn-texto peligro", () => restaurar(x)) : "" },
  ], r.lista.slice(0, 15), { vacio: "Todavía no hay respaldos. Tocá «Respaldar ahora»." }));
}

async function restaurar(x) {
  const c = await pedirTexto({ titulo: "Restaurar respaldo", subtitulo: `Se reemplazan TODOS los datos por los del ${formato.fechaHora(x.fecha)}. Antes se guarda una copia de lo actual. Escribí RESTAURAR.`,
    etiqueta: "Confirmación", minimo: 9, tipo: "text", boton: "Restaurar" });
  if (!c) return;
  await api.post("/api/sistema/respaldos/restaurar", { archivo: x.archivo, confirmacion: c });
  avisar("Respaldo restaurado. Recargando…", "exito");
  setTimeout(() => location.reload(), 1500);
}

function resultadoImportacion(r) {
  if (r.aviso) return h("div", { class: "alerta advertencia" }, h("i"), h("div", {}, h("strong", {}, `Se trajeron ${formato.numero(r.clientes)} clientes, ${r.mandados} morosos y ${r.gastos} gastos`), h("small", {}, r.aviso)));
  return h("div", { class: "alerta ok" }, h("i"), h("div", {}, h("strong", {}, `Listo: ${formato.numero(r.facturas)} facturas nuevas`),
    h("small", {}, [`Facturas ${r.primeraFactura ?? "—"} a ${r.ultimaFactura ?? "—"} (${r.desde ? formato.fecha(r.desde) : ""} – ${r.hasta ? formato.fecha(r.hasta) : ""})`,
      `${formato.numero(r.facturasYaEstaban)} ya estaban`, `${r.clientes} clientes`, `${r.mandados} morosos`, `${r.gastos} gastos`,
      `Vendido en total: ${cordobas(r.totalVendido)}`].join(" · "))));
}

function pintarHistorial() {
  const salida = h("div", { "aria-live": "polite" });
  const archivo = h("input", { type: "file", accept: ".db,.sqlite,.sqlite3", class: "sr-only", id: "archivo-historial" });
  const traer = async (fn) => {
    poner(salida, h("div", { class: "alerta info" }, h("i"), h("div", {}, h("strong", {}, "Trayendo el historial…"), h("small", {}, "Con miles de facturas puede tardar uno o dos minutos. No cierres esta pantalla."))));
    try { poner(salida, resultadoImportacion(await fn())); avisar("Historial traído.", "exito"); } catch (e) { poner(salida, h("div", { class: "alerta critico" }, h("i"), h("div", {}, h("strong", {}, "No se pudo traer"), h("small", {}, e.message)))); }
  };
  archivo.addEventListener("change", () => { if (archivo.files?.length) traer(() => api.subir("/api/equipo/importar/archivo", archivo.files[0])); });
  poner(paneles.historial, tarjeta("Traer las facturas, clientes y morosos del sistema anterior",
    h("p", {}, "Se traen todas las facturas con su MISMO número, los clientes de delivery, los morosos y los gastos. La base vieja solo se lee: no se cambia nada en ella. Si lo hacés dos veces, no se duplica nada."),
    h("div", { class: "pasos-historial" },
      h("div", { class: "opcion-historial" }, h("strong", {}, "Opción 1: desde esta computadora"),
        equipo.baseAnterior ? h("p", { class: "nota-campo" }, "Base encontrada: " + equipo.baseAnterior) : h("p", { class: "nota-campo" }, "No se encontró la base del sistema anterior en esta computadora."),
        equipo.baseAnterior ? boton("Traer historial", "btn-miel", () => traer(() => api.post("/api/equipo/importar", { usarPredeterminada: true })), "subir") : null),
      h("div", { class: "opcion-historial" }, h("strong", {}, "Opción 2: desde un respaldo"),
        h("p", { class: "nota-campo" }, "Elegí el archivo restaurante_pos.db (o la copia de respaldo que tenés)."),
        h("label", { class: "btn btn-borde", for: archivo.id }, icono("subir"), "Elegir archivo .db"), archivo)),
    salida, h("p", { class: "nota-campo" }, "Hacelo antes de empezar a vender con este sistema, así la numeración de facturas sigue donde quedó.")));
}

async function pintarDiagnostico() {
  poner(paneles.diagnostico, tarjeta("Estado del sistema", cargando()));
  const d = await api.get("/api/sistema/diagnostico");
  const fila = (t, v, ok = null) => h("div", { class: "cifra" }, h("span", {}, t), h("strong", {}, v),
    ok === null ? null : h("span", { class: "sello-estado " + (ok ? "ok" : "mal") }, ok ? "Bien" : "Revisar"));
  const horas = d.ultimoRespaldo ? (Date.now() - new Date(d.ultimoRespaldo.fecha).getTime()) / 36e5 : null;
  poner(paneles.diagnostico, tarjeta("Estado del sistema", h("div", { class: "cifras" },
    fila("Base de datos", d.baseDatos, d.baseDisponible), fila("Tamaño de la base", formato.bytes(d.bytesBase)),
    fila("Espacio libre", formato.bytes(d.bytesLibres), d.bytesLibres === 0 || d.bytesLibres > 1e9),
    fila("Último respaldo", d.ultimoRespaldo ? formato.fechaHora(d.ultimoRespaldo.fecha) : "Nunca", horas !== null && horas < 26),
    fila("Bitácora", d.bitacora.integra ? "Íntegra" : "Alterada", d.bitacora.integra), fila("Pantallas conectadas", String(d.pantallasConectadas)),
    fila("Encendido desde", formato.fechaHora(d.inicio)), fila("Versión", d.version)),
  h("h3", {}, "Errores recientes"), d.errores.length ? tabla([{ titulo: "Fecha", valor: (e) => formato.fechaHora(e.fecha) }, { titulo: "Dónde", valor: (e) => e.ruta }, { titulo: "Error", valor: (e) => e.mensaje }], d.errores)
    : vacio("Sin errores desde que se encendió.", "escudo")));
}

async function cargarDatos() {
  const [e, secciones] = await Promise.all([api.get("/api/equipo"), api.get("/api/ajustes")]);
  equipo = e;
  ajustes = Object.fromEntries(secciones.map((s) => [s.clave, s.valores]));
  equipo.negocio = ajustes.negocio?.nombreComercial;
}

async function mostrarPanel(id) {
  try {
    if (id === "conectar") pintarConectar();
    if (id === "impresoras") pintarImpresoras();
    if (id === "nube") await pintarNube();
    if (id === "historial") pintarHistorial();
    if (id === "diagnostico") await pintarDiagnostico();
  } catch (e) {
    poner(paneles[id], vacio(e.message, "escudo"));
  }
}

let actual = "conectar";

export async function montar(seccion, sesion) {
  ses = sesion;
  for (const [id] of PESTANAS) paneles[id] = h("div", { role: "tabpanel", hidden: id !== "conectar" }, cargando());
  poner(seccion, h("div", { class: "pagina" },
    cabeceraPagina("Red e impresora", "Otra computadora, impresoras, respaldo en la nube y el historial del sistema anterior."),
    pestanas((id) => { actual = id; mostrarPanel(id); }), Object.values(paneles)));
}

export async function mostrar() {
  await cargarDatos();
  await mostrarPanel(actual);
}
