// vistas/usuarios.js — Usuarios y permisos individuales: crear, editar, PIN, contraseña temporal, activar/desactivar.
"use strict";
import { h, poner, formato, avisar } from "../dom.js";
import { api } from "../api.js";
import { cabeceraPagina, tarjeta, tabla, cargando, campo, entrada, selector, dialogo, confirmar, etiquetaEstado, boton, pedirTexto } from "../ui.js";

let cuerpo = null;
let catalogo = [];
const ROLES = [["Cajero", "Cajero"], ["Gerente", "Gerente"], ["Administrador", "Administrador"]];
const PREDETERMINADOS = {
  Cajero: ["VerVentas", "CrearVentas", "OperarCaja", "PantallaCocina", "RegistrarGastos", "ReimprimirFacturas"],
  Gerente: ["VerVentas", "CrearVentas", "OperarCaja", "PantallaCocina", "RegistrarGastos", "ReimprimirFacturas", "AplicarDescuentos", "AnularFacturas",
    "ModificarPedidosEnviados", "VerGastos", "VerReportes", "ConsultarDeudas", "GestionarInventario", "AprobarCierres", "RetirarEfectivo", "VerBitacora", "VerPanelEnVivo"],
};

const COLUMNAS = [
  { titulo: "Persona", valor: (u) => h("span", {}, h("strong", {}, u.nombreCompleto), h("small", { class: "nota-campo" }, ` @${u.nombreUsuario}${u.cargo ? " · " + u.cargo : ""}`)) },
  { titulo: "Rol", valor: (u) => u.rol },
  { titulo: "Estado", valor: (u) => !u.activo ? etiquetaEstado("Inactivo", "rojo") : u.bloqueado ? etiquetaEstado("Bloqueado", "ambar") : etiquetaEstado("Activo", "verde") },
  { titulo: "PIN", valor: (u) => (u.tienePin ? "Sí" : "—"), clase: "ocultar-movil" },
  { titulo: "Permisos", valor: (u) => `${u.permisos.length} de ${catalogo.length}`, clase: "ocultar-movil" },
  { titulo: "Último acceso", valor: (u) => (u.ultimoAcceso ? formato.fechaHora(u.ultimoAcceso) : "Nunca"), clase: "ocultar-movil" },
];

function listaPermisos(marcados) {
  const cajas = catalogo.map((p) => {
    const c = h("input", { type: "checkbox", value: p.clave });
    c.checked = marcados.includes(p.clave);
    return h("label", { class: "check" }, c, h("span", {}, p.nombre));
  });
  return h("div", { class: "permisos-lista", role: "group", "aria-label": "Permisos" }, cajas);
}

const leerPermisos = (lista) => [...lista.querySelectorAll("input:checked")].map((c) => c.value);

function crear() {
  const usuario = entrada({ maxlength: 40, autocapitalize: "none" });
  const nombre = entrada({ maxlength: 80 });
  const rol = selector(ROLES, "Cajero");
  const cargo = entrada({ maxlength: 60, placeholder: "Ej.: Cajera de la mañana" });
  const telefono = entrada({ maxlength: 20, inputmode: "tel" });
  const temporal = entrada({ type: "text", autocomplete: "off" }, "Temporal" + Math.floor(1000 + Math.random() * 9000));
  const pin = entrada({ type: "password", inputmode: "numeric", maxlength: 8 });
  dialogo({ titulo: "Nuevo usuario", subtitulo: "La persona deberá cambiar la contraseña temporal la primera vez que entre.",
    contenido: [h("div", { class: "formulario" }, campo("Usuario", usuario), campo("Nombre completo", nombre), campo("Rol", rol), campo("Cargo", cargo),
      campo("Teléfono", telefono), campo("Contraseña temporal", temporal, "Anotala y entregásela a la persona."),
      campo("PIN para autorizar (opcional)", pin, "Solo gerentes y administradores."))],
    acciones: [{ texto: "Cancelar" }, { texto: "Crear usuario", clase: "btn-miel", accion: async () => {
      await api.post("/api/usuarios", { nombreUsuario: usuario.value, nombreCompleto: nombre.value, rol: rol.value, cargo: cargo.value,
        telefono: telefono.value, contrasenaTemporal: temporal.value, pin: pin.value || null });
      avisar("Usuario creado.", "exito");
      await cargar();
    } }] });
}

function editar(u) {
  const nombre = entrada({ maxlength: 80 }, u.nombreCompleto);
  const rol = selector(ROLES, u.rol);
  const cargo = entrada({ maxlength: 60 }, u.cargo || "");
  const telefono = entrada({ maxlength: 20 }, u.telefono || "");
  let permisos = listaPermisos(u.permisos);
  const contenedor = h("div", {}, permisos);
  rol.addEventListener("change", () => {
    const base = rol.value === "Administrador" ? catalogo.map((p) => p.clave) : PREDETERMINADOS[rol.value];
    permisos = listaPermisos(base);
    poner(contenedor, permisos);
  });
  dialogo({ titulo: u.nombreCompleto, subtitulo: `@${u.nombreUsuario} · creado ${formato.fecha(u.creadoEn)}`, clase: "lateral-dlg",
    contenido: [h("div", { class: "formulario" }, campo("Nombre completo", nombre), campo("Rol", rol), campo("Cargo", cargo), campo("Teléfono", telefono)),
      h("h3", {}, "Permisos individuales"), h("p", { class: "nota-campo" }, "Al cambiar el rol se cargan sus permisos típicos; después podés ajustar uno por uno. Si cambiás permisos, la persona sale de todas sus sesiones."), contenedor,
      h("hr", { class: "separador" }), h("div", { class: "filtros" },
        boton("Contraseña temporal", "btn-borde", () => restablecer(u), "llave"), boton("Cambiar PIN", "btn-borde", () => cambiarPin(u), "candado"),
        boton(u.activo ? "Desactivar" : "Activar", u.activo ? "btn-peligro" : "btn-verde", () => cambiarEstado(u)))],
    acciones: [{ texto: "Cerrar" }, { texto: "Guardar cambios", clase: "btn-miel", accion: async () => {
      await api.put("/api/usuarios/" + u.id, { nombreCompleto: nombre.value, rol: rol.value, cargo: cargo.value, telefono: telefono.value, permisos: leerPermisos(permisos) });
      avisar("Usuario actualizado.", "exito");
      await cargar();
    } }] });
}

async function restablecer(u) {
  const c = await pedirTexto({ titulo: "Contraseña temporal", subtitulo: `Para ${u.nombreCompleto}. Se cierran todas sus sesiones.`, etiqueta: "Nueva contraseña temporal", minimo: 8, tipo: "text",
    valor: "Temporal" + Math.floor(1000 + Math.random() * 9000), boton: "Restablecer" });
  if (!c) return;
  await api.post(`/api/usuarios/${u.id}/contrasena`, { contrasena: c });
  avisar("Contraseña restablecida. Entregásela a la persona.", "exito");
}

async function cambiarPin(u) {
  const pin = await pedirTexto({ titulo: "PIN de autorización", subtitulo: `Para ${u.nombreCompleto}. 4 a 8 números, que no sea 0000 ni 1234.`, etiqueta: "PIN", minimo: 4, tipo: "password", boton: "Guardar PIN" });
  if (!pin) return;
  await api.post(`/api/usuarios/${u.id}/pin`, { pin });
  avisar("PIN guardado.", "exito");
  await cargar();
}

async function cambiarEstado(u) {
  if (u.activo && !(await confirmar(`¿Desactivar a ${u.nombreCompleto}?`, "No podrá entrar y se cierran sus sesiones al instante. Su historial se conserva.", "Desactivar"))) return;
  await api.post(`/api/usuarios/${u.id}/estado`, { activo: !u.activo });
  avisar(u.activo ? "Usuario desactivado." : "Usuario activado.", "exito");
  document.querySelectorAll("dialog[open]").forEach((d) => d.close());
  await cargar();
}

async function cargar() {
  poner(cuerpo, cargando());
  try {
    const lista = await api.get("/api/usuarios");
    poner(cuerpo, tabla(COLUMNAS, lista, { alClic: editar, claseFila: (u) => (u.activo ? "" : "anulada") }));
  } catch (e) { avisar(e.message, "error"); }
}

export async function montar(seccion) {
  catalogo = await api.get("/api/usuarios/permisos");
  cuerpo = h("div");
  poner(seccion, h("div", { class: "pagina" },
    cabeceraPagina("Usuarios y permisos", "Cada persona con su usuario, su PIN y sus propios permisos. Todo cambio queda en la bitácora.",
      boton("Nuevo usuario", "btn-miel", crear, "mas")), tarjeta(null, cuerpo)));
}

export async function mostrar() {
  await cargar();
}
