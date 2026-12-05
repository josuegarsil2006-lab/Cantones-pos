# Estado del proyecto — 3 de diciembre de 2026

## Qué es
Punto de venta de Cantones Mis Delicias (Matagalpa) en C# / .NET 8, con las mismas secciones del sistema anterior en Python,
más ordenado y fácil de usar. El trabajo va por partes: **1) Administrador**, 2) Gerente, 3) Cajero.

## Hecho — Parte 1: Administrador (para revisar)
- Menú igual al sistema anterior: Inicio, Fiados, Facturas, Morosos, Clientes, Reportes, Bitácora, Mandado a cocina, Gastos,
  Cierre de caja, Productos, Usuarios, Red e impresora y Ajustes. **El administrador no vende** (el servidor lo bloquea: 403).
- Inicio: vendido hoy, facturas, efectivo, fiados, ventas por hora, pastel de pagos y de tipo de venta, lo más vendido, accesos rápidos.
- Reportes de cualquier período con pasteles y barras; el sistema comprueba que las formas de pago sumen lo vendido ("cuadra").
- Fiados (pendiente de pago) y su cobro; Morosos/mandados con abonos (PIN de gerencia); Gastos; Mandado a cocina.
- Cierre de caja como el anterior: período, fondo, conteo C$/US$, gastos y abonos, sobra/falta, reporte impreso en 80 mm.
- Productos con categorías ordenables, fotos, ofertas y agotados. Clientes de delivery.
- Red e impresora: dirección para otra computadora, impresoras (se traen del sistema anterior), respaldo a Google Drive,
  **traer el historial** (facturas con su mismo número, clientes, morosos y gastos; la base vieja solo se lee) y diagnóstico.
- Ajustes con 9 tarjetas que sí cambian algo. Se quitaron: turnos de caja, tablero de delivery, propina, dividir/combinar/mover cuentas, correo.
- Facturas, hoja de entrega y comanda con los textos y tamaños de letra de tickets.py (incluye "PENDIENTE DE PAGO" y "COBRAR AL ENTREGAR").
- Pruebas: 35 de dominio, documentos y cierre (todas pasan) + 4 de base de datos real (SQLite, corren con `dotnet test`).

## Siguiente
- Parte 2 — Gerente: En vivo, autorizar con PIN, cierre.
- Parte 3 — Cajero: venta rápida, mesas como plano real, cobro en una sola pantalla con "Pendiente de pago" y "No imprimir",
  impresión directa a las impresoras configuradas (sin ventana de Windows).

## Pendiente técnico
- Revisar y aprobar los contratos marcados en docs/CONTRATOS.md.
- Migraciones de EF Core (hoy, si el esquema cambia, la base vieja se guarda aparte y se crea una nueva).

## Cajero rediseñado (diciembre)
- Ventas: categorías en tarjetas de color + "Más vendido", cada producto separado con foto, barra inferior Mesas / Pedidos / Delivery / Venta rápida / Pendientes.
- Cuadritos con dibujo propio (mesa redonda o larga con sillas, bolsa, moto con caja, comanda), resumen chico, ✓/! de cocina y ✕ para quitar (`js/mapa.js`).
- Cobro de una pantalla (`js/cobro.js`): total gigante, sumas +20…+1000, Exacto, Limpiar, vuelto al instante, pendiente de pago, no imprimir.
- Facturas del cajero: solo lista + vista del ticket real + reimprimir (sin totales, sin anular; el servidor también lo prohíbe).
- Fiados y Morosos del cajero piden el PIN de gerencia (`/api/pin/verificar`, 5 min de gracia).
- Productos: "Subir fotos" en bloque (une cada foto con el producto por el nombre del archivo).
- Pendiente: fotos reales del menú (el Facebook no se puede leer desde aquí), abrir la gaveta por impresora directa.

## Gerente / Administrador / clientes (diciembre 2026)
- Administrador = sistema, sin plata: Clientes, Bitácora, Productos, Usuarios, Red e impresora, Ajustes (+ respaldos). No vende ni ve ventas, reportes, facturas, fiados, gastos ni cierres (se aplica en `Usuario.ListaPermisos`, también a registros viejos; el servidor responde 403).
- Gerente = operación y plata + base de clientes (`Permiso.GestionarClientes`, implícito).
- Clientes: el cajero busca por nombre/teléfono al abrir Delivery; los datos se guardan/actualizan en la base (por teléfono, o por nombre) al asignar y al cobrar (cuenta el pedido). Búsqueda sin importar mayúsculas ni tildes ("josue" = "Josué"); teléfono sin guiones.
- Pestaña de ventas (`estado.pestana`): tras cobrar/mandar a cocina/cancelar se vuelve a la pestaña elegida; se recuerda en sessionStorage.
- Secciones del panel: ahora ocupan el alto y se desplazan por dentro (antes se cortaban).
