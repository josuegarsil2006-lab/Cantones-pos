// vistas/productos.js — Productos del menú (como el sistema anterior): categorías con su orden a la izquierda,
// los platos con foto a la derecha. Crear, editar, agotar, cambiar foto y eliminar.
"use strict";
import { h, poner, cordobas, formato, avisar, icono } from "../dom.js";
import { api } from "../api.js";
import { cabeceraPagina, cargando, vacio, boton, dialogo, campo, entrada, selector, interruptor, confirmar, pedirTexto, alServidor } from "../ui.js";

let panelCategorias = null;
let rejilla = null;
let buscar = null;
let resumen = null;
let catalogo = { categorias: [], productos: [] };
let filtroCategoria = "";

async function cargar() {
  try {
    catalogo = await api.get("/api/productos");
    pintarCategorias();
    pintarProductos();
  } catch (e) {
    poner(rejilla, vacio(e.message, "escudo"));
  }
}

async function mover(c, paso) {
  const ids = catalogo.categorias.map((x) => x.id);
  const i = ids.indexOf(c.id);
  const j = i + paso;
  if (j < 0 || j >= ids.length) return;
  [ids[i], ids[j]] = [ids[j], ids[i]];
  await api.post("/api/productos/categorias/orden", { ids });
  await cargar();
}

async function renombrar(c) {
  const nombre = await pedirTexto({ titulo: "Renombrar categoría", subtitulo: "Sus productos se cambian solos.", etiqueta: "Nombre", minimo: 2, tipo: "text", valor: c.nombre, boton: "Guardar" });
  if (!nombre) return;
  await api.put("/api/productos/categorias/" + c.id, { nombre });
  avisar("Categoría renombrada.", "exito");
  await cargar();
}

async function eliminarCategoria(c) {
  if (!(await confirmar("Eliminar categoría", `¿Eliminar «${c.nombre}»? Tiene que estar vacía.`, "Eliminar"))) return;
  await api.borrar("/api/productos/categorias/" + c.id);
  avisar("Categoría eliminada.", "exito");
  await cargar();
}

async function nuevaCategoria() {
  const nombre = await pedirTexto({ titulo: "Nueva categoría", etiqueta: "Nombre", minimo: 2, tipo: "text", boton: "Crear" });
  if (!nombre) return;
  await api.post("/api/productos/categorias", { nombre });
  avisar("Categoría creada.", "exito");
  await cargar();
}

function filaCategoria(c, i, total) {
  const flecha = (paso, texto) => h("button", { type: "button", class: "boton-icono", disabled: i + paso < 0 || i + paso >= total, "aria-label": texto, dataset: { mover: paso, id: c.id } }, paso < 0 ? "↑" : "↓");
  return h("li", { class: "categoria" + (filtroCategoria === c.nombre ? " activa" : "") },
    h("button", { type: "button", class: "nombre-categoria", dataset: { filtro: c.nombre } }, h("b", {}, `${i + 1}.`), h("span", {}, c.nombre), h("small", {}, String(c.productos))),
    h("span", { class: "botones-categoria" }, flecha(-1, `Subir ${c.nombre}`), flecha(1, `Bajar ${c.nombre}`),
      h("button", { type: "button", class: "boton-icono", "aria-label": `Renombrar ${c.nombre}`, dataset: { renombrar: c.id } }, icono("editar")),
      h("button", { type: "button", class: "boton-icono", "aria-label": `Eliminar ${c.nombre}`, dataset: { eliminar: c.id } }, icono("basura"))));
}

function pintarCategorias() {
  const total = catalogo.categorias.length;
  poner(panelCategorias, h("h2", {}, "Categorías"), h("p", { class: "nota-campo" }, "Este orden es el que sale en Ventas. Tocá una para ver solo sus platos."),
    h("button", { type: "button", class: "nombre-categoria todas" + (filtroCategoria ? "" : " activa"), dataset: { filtro: "" } }, "Todas", h("small", {}, String(catalogo.productos.length))),
    h("ol", { class: "lista-categorias" }, catalogo.categorias.map((c, i) => filaCategoria(c, i, total))),
    boton("Nueva categoría", "btn-borde", nuevaCategoria, "mas"));
}

function tarjetaProducto(p) {
  const foto = p.fotoRuta ? h("img", { src: p.fotoRuta, alt: "", loading: "lazy" }) : h("span", { class: "sin-foto" }, icono("foto"), "Sin foto");
  return h("article", { class: "producto-admin" + (p.disponible ? "" : " agotado") },
    h("button", { type: "button", class: "foto-producto", dataset: { editar: p.id }, "aria-label": `Editar ${p.nombre}` }, foto,
      p.esOferta ? h("span", { class: "etiqueta miel" }, "Oferta") : null, p.disponible ? null : h("span", { class: "etiqueta rojo" }, "Agotado")),
    h("div", { class: "datos-producto" }, h("strong", {}, p.nombre), h("small", {}, p.categoria), h("b", { class: "precio" }, cordobas(p.precio))),
    h("div", { class: "botones-producto" },
      h("button", { type: "button", class: "btn btn-borde btn-chico", dataset: { editar: p.id } }, "Editar"),
      h("button", { type: "button", class: "btn btn-chico " + (p.disponible ? "btn-suave" : "btn-verde"), dataset: { disponible: p.id } }, p.disponible ? "Agotar" : "Activar"),
      h("button", { type: "button", class: "btn btn-chico btn-texto peligro", dataset: { quitar: p.id }, "aria-label": `Eliminar ${p.nombre}` }, icono("basura"))));
}

function pintarProductos() {
  const t = (buscar.value || "").trim().toLowerCase();
  const lista = catalogo.productos.filter((p) => (!filtroCategoria || p.categoria === filtroCategoria) &&
    (!t || p.nombre.toLowerCase().includes(t) || p.categoria.toLowerCase().includes(t)));
  const agotados = catalogo.productos.filter((p) => !p.disponible).length;
  resumen.textContent = `${formato.numero(catalogo.productos.length)} productos · ${agotados} agotados · ${catalogo.categorias.length} categorías`;
  poner(rejilla, lista.length ? lista.map(tarjetaProducto) : vacio("No hay productos con esa búsqueda.", "cuadros"));
}

function formularioProducto(p) {
  const c = {
    nombre: entrada({ maxlength: 150 }, p?.nombre || ""),
    precio: entrada({ type: "number", min: 0, step: "any", inputmode: "decimal" }, p?.precio ?? ""),
    categoria: selector(catalogo.categorias.map((x) => [x.nombre, x.nombre]), p?.categoria || filtroCategoria || catalogo.categorias[0]?.nombre),
    modificadores: entrada({ maxlength: 500, placeholder: "Ej.: sin cebolla, extra salsa, picante" }, p?.modificadores || ""),
    nota: entrada({ maxlength: 200, placeholder: "Sale en la comanda de cocina" }, p?.notaCocina || ""),
    disponible: interruptor("Disponible para vender", p ? p.disponible : true),
    oferta: interruptor("Está en oferta", p?.esOferta || false),
    textoOferta: entrada({ maxlength: 150, placeholder: "Ej.: 2x1 los viernes" }, p?.descripcionOferta || ""),
  };
  return c;
}

function leer(c) {
  return { nombre: c.nombre.value.trim(), precio: Number(c.precio.value), categoria: c.categoria.value, disponible: c.disponible.input.checked,
    modificadores: c.modificadores.value.trim(), notaCocina: c.nota.value.trim() || null, esOferta: c.oferta.input.checked, descripcionOferta: c.textoOferta.value.trim() || null };
}

function editorFoto(p) {
  if (!p) return h("p", { class: "nota-campo" }, "Guardá el producto primero; después le ponés la foto.");
  const archivo = h("input", { type: "file", accept: "image/jpeg,image/png,image/webp", class: "sr-only", id: "foto-" + p.id });
  const vista = h("div", { class: "vista-foto" }, p.fotoRuta ? h("img", { src: p.fotoRuta, alt: "Foto actual" }) : h("span", { class: "sin-foto" }, icono("foto"), "Sin foto"));
  archivo.addEventListener("change", async () => {
    if (!archivo.files?.length) return;
    try {
      const nuevo = await api.subir(`/api/productos/${p.id}/foto`, archivo.files[0]);
      poner(vista, h("img", { src: nuevo.fotoRuta, alt: "Foto nueva" }));
      avisar("Foto guardada.", "exito");
      await cargar();
    } catch (e) { avisar(e.message, "error"); }
  });
  return h("div", { class: "editor-foto" }, vista, h("div", { class: "botones-fila" },
    h("label", { class: "btn btn-borde", for: archivo.id }, icono("subir"), p.fotoRuta ? "Cambiar foto" : "Subir foto"), archivo,
    p.fotoRuta ? boton("Quitar foto", "btn-texto peligro", async () => { await api.borrar(`/api/productos/${p.id}/foto`); avisar("Foto quitada.", "exito"); await cargar(); }) : null),
    h("p", { class: "nota-campo" }, "JPG, PNG o WEBP de menos de 4 MB."));
}

function editar(p = null) {
  if (!catalogo.categorias.length) { avisar("Primero creá una categoría.", "error"); return; }
  const c = formularioProducto(p);
  dialogo({ titulo: p ? p.nombre : "Nuevo producto", subtitulo: p ? `${p.categoria} · ${cordobas(p.precio)}` : "Sale en Ventas apenas lo guardés.", clase: "lateral-dlg",
    contenido: [editorFoto(p), h("div", { class: "formulario" },
      h("div", { class: "completo" }, campo("Nombre del plato", c.nombre)), campo("Precio (C$)", c.precio), campo("Categoría", c.categoria),
      h("div", { class: "completo" }, campo("Opciones para cocina (separadas por coma)", c.modificadores)), h("div", { class: "completo" }, campo("Nota fija para cocina", c.nota)),
      h("div", { class: "completo" }, c.disponible.nodo), h("div", { class: "completo" }, c.oferta.nodo), h("div", { class: "completo" }, campo("Texto de la oferta", c.textoOferta)))],
    acciones: [{ texto: "Cancelar" }, { texto: p ? "Guardar cambios" : "Crear producto", clase: "btn-miel", accion: async () => {
      const guardado = p ? await api.put("/api/productos/" + p.id, leer(c)) : await api.post("/api/productos", leer(c));
      avisar(p ? "Producto guardado." : "Producto creado. Ahora le podés poner foto.", "exito");
      await cargar();
      if (!p) editar(guardado);
    } }] });
  setTimeout(() => c.nombre.focus(), 60);
}

async function alternar(p) {
  await api.post(`/api/productos/${p.id}/disponible`, { disponible: !p.disponible });
  avisar(p.disponible ? `${p.nombre} quedó agotado (no sale en Ventas).` : `${p.nombre} está disponible otra vez.`, "exito");
  await cargar();
}

async function eliminar(p) {
  if (!(await confirmar("Eliminar producto", `¿Eliminar «${p.nombre}»? Las facturas viejas no cambian. Si solo se acabó, mejor tocá «Agotar».`, "Eliminar"))) return;
  await api.borrar("/api/productos/" + p.id);
  avisar("Producto eliminado.", "exito");
  await cargar();
}

/** Un solo escuchador por panel (delegación de eventos). */
function conectar() {
  panelCategorias.addEventListener("click", async (ev) => {
    const b = ev.target.closest("button");
    if (!b) return;
    const c = catalogo.categorias.find((x) => String(x.id) === (b.dataset.id || b.dataset.renombrar || b.dataset.eliminar));
    try {
      if (b.dataset.filtro !== undefined) { filtroCategoria = b.dataset.filtro; pintarCategorias(); pintarProductos(); }
      else if (b.dataset.mover) await mover(c, Number(b.dataset.mover));
      else if (b.dataset.renombrar) await renombrar(c);
      else if (b.dataset.eliminar) await eliminarCategoria(c);
    } catch (e) { avisar(e.message, "error"); }
  });
  rejilla.addEventListener("click", async (ev) => {
    const b = ev.target.closest("button");
    const id = b && (b.dataset.editar || b.dataset.disponible || b.dataset.quitar);
    const p = id && catalogo.productos.find((x) => String(x.id) === id);
    if (!p) return;
    try {
      if (b.dataset.editar) editar(p);
      else if (b.dataset.disponible) await alternar(p);
      else if (b.dataset.quitar) await eliminar(p);
    } catch (e) { avisar(e.message, "error"); }
  });
  buscar.addEventListener("input", pintarProductos);
}

// ---------- Fotos en bloque ----------

const sinTildes = (t) => t.normalize("NFD").replace(/[̀-ͯ]/g, "").toLowerCase().replace(/\.[a-z0-9]+$/, "").replace(/[^a-z0-9]+/g, " ").trim();

/** Busca el producto cuyo nombre se parece más al nombre del archivo ("arroz cantones 150.jpg"). */
function productoParaArchivo(nombreArchivo) {
  const clave = sinTildes(nombreArchivo);
  const exacto = catalogo.productos.find((p) => sinTildes(p.nombre) === clave);
  if (exacto) return exacto;
  const palabras = clave.split(" ").filter(Boolean);
  let mejor = null;
  let puntos = 0;
  for (const p of catalogo.productos) {
    const nombre = sinTildes(p.nombre).split(" ");
    const comunes = palabras.filter((w) => nombre.includes(w)).length;
    const pt = comunes / Math.max(palabras.length, nombre.length);
    if (pt > puntos) { puntos = pt; mejor = p; }
  }
  return puntos >= 0.6 ? mejor : null;
}

/** El dueño elige muchas fotos de golpe; cada una se une al producto con el mismo nombre y se revisa antes de subir. */
function fotosEnBloque() {
  const archivo = h("input", { type: "file", accept: "image/jpeg,image/png,image/webp", multiple: true, class: "sr-only", id: "fotos-bloque" });
  const lista = h("div", { class: "pila" }, h("p", { class: "nota-campo" }, "Ponele a cada foto el nombre del plato, por ejemplo «Arroz Cantones 150.jpg». El sistema las une solas y vos revisás antes de subir."));
  let pares = [];
  const pintarLista = () => poner(lista, pares.map((x, i) => h("div", { class: "fila-foto" }, h("span", {}, x.archivo.name),
    selector([["", "— sin producto —"], ...catalogo.productos.map((p) => [String(p.id), p.nombre])], x.producto ? String(x.producto.id) : ""),
  )));
  archivo.addEventListener("change", () => {
    pares = [...archivo.files].map((f) => ({ archivo: f, producto: productoParaArchivo(f.name) }));
    pintarLista();
    [...lista.querySelectorAll("select")].forEach((sel, i) => sel.addEventListener("change", () => { pares[i].producto = catalogo.productos.find((p) => String(p.id) === sel.value) ?? null; }));
  });
  dialogo({ titulo: "Subir fotos del menú", subtitulo: "Varias fotos a la vez.", contenido: [
    h("label", { class: "btn btn-borde", for: "fotos-bloque" }, icono("subir"), "Elegir fotos"), archivo, lista ],
  acciones: [{ texto: "Cancelar" }, { texto: "Subir fotos", clase: "btn-miel", accion: async () => {
    const listas = pares.filter((x) => x.producto);
    if (!listas.length) { avisar("Elegí al menos una foto con su producto.", "error"); return false; }
    let ok = 0;
    for (const x of listas) {
      try { await api.subir(`/api/productos/${x.producto.id}/foto`, x.archivo); ok++; } catch (e) { avisar(`${x.archivo.name}: ${e.message}`, "error"); }
    }
    avisar(`${ok} foto(s) guardadas.`, "exito");
    await cargar();
  } }] });
}

export async function montar(seccion) {
  buscar = h("input", { type: "search", class: "entrada", placeholder: "Buscar producto o categoría…", "aria-label": "Buscar producto" });
  panelCategorias = h("aside", { class: "tarjeta panel-categorias", "aria-label": "Categorías" });
  rejilla = h("div", { class: "rejilla-productos", "aria-live": "polite" }, cargando());
  resumen = h("p", {}, "");
  poner(seccion, h("div", { class: "pagina" },
    h("div", { class: "pagina-cab" }, h("div", {}, h("h1", {}, "Productos del menú"), resumen),
      h("div", { class: "acciones" }, buscar, boton("Subir fotos", "btn-borde", fotosEnBloque, "subir"), boton("Nuevo producto", "btn-miel", () => editar(), "mas"))),
    h("div", { class: "productos-admin" }, panelCategorias, rejilla)));
  conectar();
  alServidor(seccion, ["menu"], cargar);
}

export async function mostrar() {
  await cargar();
}
