# Cantones Mis Delicias — Sistema de caja en C#

Versión nueva del sistema, escrita en **C# / .NET 8**. Vive en su propia carpeta: el sistema Python (`app_web`) **no se toca** y se puede seguir usando mientras tanto.

## Documentación

| Archivo | Qué contiene |
|---|---|
| [`CLAUDE.md`](CLAUDE.md) | Constitución del proyecto: las reglas que limitan al agente de IA (capas, contratos, seguridad, estilo). |
| [`STATE.md`](STATE.md) | Estado vivo: qué está hecho, qué sigue y las decisiones tomadas. |
| [`docs/CONTRATOS.md`](docs/CONTRATOS.md) | Las interfaces escritas a mano en `Application/Interfaces` y qué hace cada una. |
| [`docs/AUDITORIA-SEGURIDAD.md`](docs/AUDITORIA-SEGURIDAD.md) | Auditoría red-team: ataques probados, hallazgos, parches y cómo se verificó cada uno. |
| [`docs/RFC-dependencias.md`](docs/RFC-dependencias.md) | Gobernanza de dependencias: cada paquete justificado y el riesgo aceptado de SQLite. |

## Cómo arrancarlo en Windows

1. Abrí una terminal (PowerShell) en esta carpeta (`CantonesPOS_CSharp`).
2. Revisá que tenés .NET 8 o más nuevo:
   ```
   dotnet --version
   ```
3. Arrancá el sistema (la primera vez descarga los paquetes, tarda un poco):
   ```
   dotnet run --project src/Cantones.Api
   ```
4. Abrí Chrome en **http://localhost:5080**

La primera vez te pide crear las tres cuentas: **Administrador, Gerente y Cajero** (con PIN de autorización para Administrador y Gerente). Las demás personas se crean después en **Usuarios y permisos**.

### Qué pasa con tus datos
- Al primer arranque copia los **productos, categorías, mesas y fotos** del sistema anterior (`../app_web/instance/restaurante_pos.db`). Esa base solo se **lee**; nunca se modifica.
- Los datos nuevos se guardan en `src/Cantones.Api/datos/cantones.db`.
- Si no encuentra el sistema anterior, carga el menú desde `menu-inicial.json` (el mismo menú exportado).

### Usarlo desde el teléfono
**Mismo WiFi:** abrí `http://IP-DE-LA-COMPU:5080` (la IP sale con `ipconfig`). Si Windows pregunta por el firewall, permití redes privadas.

**Desde cualquier lugar (sin estar en el restaurante):** con Cloudflare Tunnel (gratis) y un dominio propio:
1. Creá una cuenta en Cloudflare y agregá tu dominio (ej. `cantonesmisdelicias.com`).
2. Instalá `cloudflared` en la compu de caja y en el panel de Cloudflare: *Networking → Tunnels → Create Tunnel*.
3. Apuntá un subdominio (ej. `pos.cantonesmisdelicias.com`) a `http://localhost:5080` e instalá el túnel como servicio de Windows.
4. En `src/Cantones.Api/appsettings.json` poné `"ConfiarEnProxy": true` (para ver la IP real de cada equipo en la bitácora).
5. En el teléfono abrí `https://pos.cantonesmisdelicias.com` → menú del navegador → **Agregar a pantalla de inicio**. Queda como app.
La caja sigue funcionando aunque se caiga el internet; solo el acceso de afuera se corta.

### Imprimir sin que salga la ventana de impresión
Creá un acceso directo de Chrome con:
```
chrome.exe --kiosk-printing http://localhost:5080
```
y dejá la impresora térmica como predeterminada. La factura y la comanda salen solas, en 80 mm.

## Pruebas
```
dotnet test
```

## Modo demostración (sin internet, sin base de datos)
```
dotnet run --project src/Cantones.Api -p:SinEF=true
```
Usa memoria: al cerrar se borra todo. Sirve para enseñar el sistema.

## Estructura
```
src/Cantones.Domain          Reglas del negocio (pedidos, facturas, usuarios)
src/Cantones.Application     Casos de uso, pagos (Strategy), factura y comanda (Factory)
src/Cantones.Infrastructure  Base de datos (EF Core + SQLite), contraseñas, importador
src/Cantones.Api             Servidor web + pantallas (wwwroot)
tests/Cantones.Tests         Pruebas xUnit
```

## Seguridad (contra ataques y contra robos internos)
- Permisos individuales revisados en el servidor en cada petición; desactivar a alguien lo saca al instante.
- PIN de gerente (5 errores lo bloquean 10 min) para descuentos, anulaciones, retiros, quitar platos enviados y reabrir cierres.
- Cierre ciego de caja: el cajero no ve el efectivo esperado; el cierre lo aprueba otra persona.
- Facturas que nunca se borran; reimpresiones marcadas COPIA; cobro con clave única (no se cobra dos veces).
- Bitácora con huellas encadenadas: si alguien la altera directo en la base, el sistema lo detecta.
Contraseñas con hash (ASP.NET Core Identity), bloqueo tras 5 intentos fallidos, límite de intentos por minuto, cookie HttpOnly + SameSite estricta, protección CSRF, CSP estricta y mensajes de error que no revelan detalles internos.
