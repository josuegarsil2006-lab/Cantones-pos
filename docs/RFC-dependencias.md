# [DEPENDENCY RFC] Paquetes NuGet del proyecto

Cada paquete externo se justifica aquí antes de agregarse. El resto del sistema usa solo lo que trae .NET 8.

## 1. Microsoft.EntityFrameworkCore.Sqlite 8.0.11
- **Para qué:** guardar pedidos, facturas, productos y usuarios en un archivo SQLite (`datos/cantones.db`) con Code-First y consultas LINQ parametrizadas (sin SQL en texto, sin inyección).
- **Por qué este:** es el ORM oficial de Microsoft, versión LTS igual que .NET 8. SQLite no necesita servidor: funciona en la compu de caja sin instalar nada más.
- **Alternativas descartadas:** Dapper (obliga a escribir SQL a mano), ADO.NET puro (mucho código repetido).
- **Riesgo:** bajo. Mantenido por Microsoft. Cambiar a SQL Server o PostgreSQL en la nube es cambiar una línea (`UseSqlite` → `UseNpgsql`).
- **Incluye:** Microsoft.Data.Sqlite, que también se usa para leer (solo lectura) la base del sistema Python.

## 2. xunit 2.9.2, xunit.runner.visualstudio 2.8.2, Microsoft.NET.Test.Sdk 17.11.1 (solo pruebas)
- **Para qué:** pruebas automáticas del dominio y de los pagos (`dotnet test`).
- **Por qué:** es el estándar de .NET y lo pide la rúbrica. No viaja con la aplicación.
- **Riesgo:** ninguno en producción.

## Lo que NO se usa y por qué
- Frameworks de JavaScript (React, Vue, jQuery): la rúbrica pide HTML/CSS/JS puro.
- Bibliotecas de CSS (Bootstrap, Tailwind): el diseño es propio con los colores de la marca.
- La letra Plus Jakarta Sans va incluida en `wwwroot/fonts` (licencia SIL OFL), no se descarga de internet.

## Riesgo aceptado: NU1903 / GHSA-2m69-gcr7-jv3q (SQLite nativo)
EF Core 8.0.11 arrastra SQLitePCLRaw.lib.e_sqlite3. La alerta sigue activa incluso en 2.1.11 (no hay versión corregida en NuGet).
Decisión: suprimir SOLO esa alerta en Directory.Build.props (NuGetAuditSuppress), sin apagar la auditoría de las demás.
Mitigación: toda consulta es parametrizada vía EF/LINQ; solo el administrador importa respaldos .db y nunca se abren .db de origen desconocido.
Revisar al actualizar EF Core.
