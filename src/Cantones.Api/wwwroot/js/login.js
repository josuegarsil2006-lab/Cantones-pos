// login.js — Ingreso y configuración del primer arranque.
"use strict";
import { api } from "./api.js";

const $ = (s) => document.querySelector(s);

function mostrarError(id, texto) {
  const el = $(id);
  el.textContent = texto;
  el.hidden = !texto;
}

function destinoPorRol() {
  return "/app.html";
}

async function ingresar(evento) {
  evento.preventDefault();
  const boton = evento.submitter;
  mostrarError("#error-login", "");
  boton.disabled = true;
  try {
    const usuario = await api.post("/api/auth/login", { usuario: $("#usuario").value.trim(), contrasena: $("#contrasena").value });
    location.href = destinoPorRol(usuario.rol);
  } catch (e) {
    mostrarError("#error-login", e.message);
    $("#contrasena").value = "";
    $("#contrasena").focus();
  } finally {
    boton.disabled = false;
  }
}

function leerCuenta(form, rol) {
  return {
    nombreUsuario: form.elements[rol + "-usuario"].value.trim(),
    nombreCompleto: form.elements[rol + "-nombre"].value.trim(),
    contrasena: form.elements[rol + "-contrasena"].value,
    pin: form.elements[rol + "-pin"]?.value || null,
  };
}

async function configurar(evento) {
  evento.preventDefault();
  const form = evento.currentTarget;
  mostrarError("#error-inicio", "");
  evento.submitter.disabled = true;
  try {
    await api.post("/api/auth/configuracion-inicial", {
      administrador: leerCuenta(form, "Administrador"),
      gerente: leerCuenta(form, "Gerente"),
      cajero: leerCuenta(form, "Cajero"),
    });
    form.hidden = true;
    $("#form-login").hidden = false;
    $("#usuario").value = leerCuenta(form, "Cajero").nombreUsuario;
    $("#contrasena").focus();
  } catch (e) {
    mostrarError("#error-inicio", e.message);
  } finally {
    evento.submitter.disabled = false;
  }
}

async function iniciar() {
  $("#form-login").addEventListener("submit", ingresar);
  $("#form-inicio").addEventListener("submit", configurar);
  try {
    const estado = await api.get("/api/auth/estado");
    if (estado.necesitaConfiguracion) {
      $("#form-login").hidden = true;
      $("#form-inicio").hidden = false;
      return;
    }
    const destino = estado.usuario ? destinoPorRol(estado.usuario.rol) : null;
    if (destino) { location.href = destino; return; }
  } catch { /* sin servidor: el formulario igual queda visible */ }
  $("#usuario").focus();
}

iniciar();
