// ticket.js — Dibuja un DocumentoImpresion del servidor como papel de 80 mm.
// Se usa dentro de un marco oculto (la caja llama a pintarDocumento) o solo, con ?factura=ID.
"use strict";

const TAMANOS = [7.2, 7.5, 8, 8.2, 8.5, 9, 9.5, 10, 10.5, 11, 12, 13, 16];

/** El tamaño en puntos del sistema anterior se vuelve una clase (pt-9_5): nada de estilos en línea. */
function claseTamano(puntos) {
  const n = Number(puntos) || 8.5;
  const cercano = TAMANOS.reduce((a, b) => (Math.abs(b - n) < Math.abs(a - n) ? b : a));
  return "pt-" + String(cercano).replace(".", "_");
}

function linea(l) {
  if (l.esSeparador) return Object.assign(document.createElement("hr"), { className: "sep" });
  const p = document.createElement("p");
  p.className = ["l", claseTamano(l.puntos), l.centrado ? "centro" : "", l.negrita === false ? "normal-peso" : "", l.derecha != null ? "fila" : ""]
    .filter(Boolean).join(" ");
  if (l.derecha === null || l.derecha === undefined) {
    p.textContent = l.texto;
    return p;
  }
  const izq = document.createElement("span");
  const der = document.createElement("span");
  izq.textContent = l.texto;
  der.textContent = l.derecha;
  p.append(izq, der);
  return p;
}

function pintarDocumento(doc) {
  const papel = document.getElementById("papel");
  papel.className = "papel " + (["factura", "entrega"].includes(doc.tipo) ? doc.tipo : "comanda");
  papel.replaceChildren();
  if (doc.tipo === "factura") {
    const logo = document.createElement("img");
    logo.className = "logo";
    logo.src = "/img/logo-factura.png";
    logo.alt = "";
    papel.append(logo);
  }
  for (const l of doc.lineas) papel.append(linea(l));
  document.title = doc.titulo;
}

window.pintarDocumento = pintarDocumento;

async function vistaSuelta() {
  const parametros = new URLSearchParams(location.search);
  const modo = parametros.get("modo");
  if (modo === "impresion") return;
  if (modo !== "vista") {
    document.getElementById("barra-vista").hidden = false;
    document.getElementById("btn-imprimir").addEventListener("click", () => window.print());
  }
  const id = Number(parametros.get("factura"));
  if (!id) return;
  const r = await fetch("/api/facturas/" + id + "/ticket", { credentials: "same-origin" });
  if (r.ok) pintarDocumento(await r.json());
  else document.getElementById("papel").textContent = "No se encontró la factura.";
}

vistaSuelta();
