# Adversarial AI Red-Team Security Audit

**Project:** Cantones Mis Delicias POS
**Courses:** COP2830 C# Programming I · COP2830 Web Development I
**Author:** Josué (lead architect) — audit run with an AI agent in Offensive Security Auditor persona
**Last updated:** 5 December 2026

---

## 1. Scope and method

The audit covers the whole running system: the ASP.NET Core Minimal API, the EF Core data
layer, the middleware pipeline and the framework-free browser client in `wwwroot/`.

The method was the one both course specifications require:

1. **Attack.** An AI agent was configured as an offensive security auditor and pointed at the
   backend controllers and the DOM logic, looking for SQL injection, broken access control,
   stack-trace leakage, client-side script injection, form bypass and unencrypted local data.
2. **Find.** Each candidate issue was reproduced against a running instance or located in the
   source before being accepted as a finding.
3. **Patch.** Fixes were written in C# or JavaScript, never by hiding the symptom in the UI.
4. **Prove.** Each patch was verified, and the verification method is stated honestly below.
   Where a check has not been executed yet, the status says so.

**Status vocabulary used in this document**

| Status | Meaning |
|---|---|
| `Verified` | Reproduced against a running instance after the patch, or covered by a passing automated test. |
| `Code review` | The control exists and was read in the source, but no exploit run has been executed against it yet. |
| `Pending` | Not yet verified. Listed in section 6. |

---

## 2. Findings summary

| # | Finding | Class (OWASP) | Severity | Status |
|---|---|---|---|---|
| F-01 | Administrator could reach cashier-only endpoints | A01 Broken Access Control | High | Verified |
| F-02 | Legacy user records missed newly added permissions | A01 Broken Access Control | Medium | Verified |
| F-03 | Unhandled exceptions could leak internals | A05 Security Misconfiguration | Medium | Code review |
| F-04 | State-changing requests needed origin proof | A01 / CSRF | High | Code review |
| F-05 | Customer-supplied text rendered into the page | A03 Injection (DOM XSS) | High | Code review |
| F-06 | Repeated charge could bill a customer twice | Business logic | High | Verified |
| F-07 | Backup import could collide with live invoice numbers | Data integrity | Medium | Verified |
| F-08 | Vulnerable native SQLite package pulled in by EF Core | A06 Vulnerable Components | High | Verified |

---

## 3. Findings in detail

### F-01 — Administrator could reach cashier-only endpoints

**Attack.** Signed in as `administrador` and issued requests directly to the selling endpoints,
bypassing the interface, which does not show those buttons to that role.

**Why it mattered.** The administrator is the role that audits the business: it reads the
tamper-evident log, closes the cash drawer and reviews reports. If the same account can also
create sales, separation of duties collapses and the audit trail stops being independent.

**Patch.** Authorisation is not a property of the role name. Every endpoint declares the
permission it needs, and the server checks the caller's effective permissions on each request:

```csharp
// Api/Endpoints/EndpointsAdministracion.cs
g.MapGet("/hoy", (ServicioFacturas s, CancellationToken ct) => s.DeHoyAsync(ct))
 .RequiereAlguno(Permiso.VerVentas, Permiso.VerPanelEnVivo);
```

```csharp
// Domain/Permisos.cs — the administrator is built without CrearVentas
Administrador = (Cajero | AnularFacturas | ... | GestionarRespaldos) & ~CrearVentas;
```

**Verification.** `Verified`. With an administrator session, the selling endpoints answer
`403 Forbidden` while the administration endpoints answer `200`. Hiding the button was never
treated as the control; the control is the server check.

---

### F-02 — Legacy user records missed newly added permissions

**Attack.** Added a new permission (`GestionarClientes`) to the system, then signed in with an
administrator account created before that permission existed.

**Finding.** The stored permission mask was an old value. Because the effective set was computed
by masking the stored bits, a right added later could never appear, so a legitimate
administrator silently lost access to a module. The mirror of this bug is the dangerous one: a
stored mask that is too wide would keep granting a right after the role was supposed to lose it.

**Patch.** Effective permissions are derived from the role at read time instead of being trusted
from the stored mask:

```csharp
// Domain/Entidades/Usuario.cs
var p = (Permiso)Permisos & Validos;
if (Rol == Rol.Administrador) p = Domain.Permisos.Administrador;
if (Rol == Rol.Gerente) p = (p | GestionarClientes)
    & ~(VerBitacora | VerPanelEnVivo | CerrarCaja | VerEstadisticas);
```

**Verification.** `Verified`. Covered by the xUnit test
`Administrador_viejo_con_permisos_incompletos_igual_ve_clientes`, which builds a user with an
outdated mask and asserts the effective set.

---

### F-03 — Unhandled exceptions could leak internals

**Attack.** Probed endpoints with malformed payloads and out-of-range identifiers to try to
surface a .NET stack trace, a file path or a SQL fragment in the HTTP response.

**Patch.** A global exception middleware sits second in the pipeline, converts known error types
into deliberate status codes, and collapses everything else into one generic message. The real
exception goes only to the server log.

```csharp
// Api/Seguridad/Middlewares.cs
catch (ErrorDeNegocio e)       { await Responder(ctx, 400, new { error = e.Message }); }
catch (ErrorDePermiso e)       { await Responder(ctx, 403, new { error = e.Message }); }
catch (ErrorDeAutorizacion e)  { await Responder(ctx, 428, new { ..., autorizacion = true }); }
catch (Exception e) when (!ctx.Response.HasStarted)
{
    _log.LogError(e, "Error no controlado en {Ruta}", ctx.Request.Path);
    await Responder(ctx, 500, new { error = "Ocurrió un error. Intentá de nuevo." });
}
```

The `428 Precondition Required` branch is the system's step-up authorisation: a sensitive action
asks for a manager PIN instead of being silently refused.

**Verification.** `Code review`. The middleware is registered before the endpoints in
`Program.cs` and every branch returns a fixed message. A forced-error run is listed in section 6.

---

### F-04 — State-changing requests needed origin proof

**Attack.** Considered a cross-site request forgery: a page on another origin causing the
browser to send an authenticated write to this system using the session cookie.

**Patch.** Two independent controls:

1. Every request that changes data must carry the header `X-Cantones: 1`. A cross-origin page
   cannot set a custom header without a successful CORS preflight, which this server does not
   grant.
2. The session cookie is `HttpOnly` with `SameSite=Strict`, so it is not attached to
   cross-site requests in the first place.

```csharp
// Api/Seguridad/Middlewares.cs
public const string Encabezado = "X-Cantones";
var cambia = !HttpMethods.IsGet(ctx.Request.Method) && !HttpMethods.IsHead(ctx.Request.Method);
```

**Verification.** `Code review`. The middleware is registered for every non-GET request. A live
cross-origin probe is listed in section 6.

---

### F-05 — Customer-supplied text rendered into the page

**Attack.** Stored and reflected DOM XSS. Customer names, delivery addresses and order notes are
typed by the cashier and later rendered in several screens, so a payload such as
`<img src=x onerror=...>` entered as a customer name would run on every screen that lists it.

**Patch.** The client has exactly one way to build DOM nodes, and that way cannot produce markup
from data. There is no `innerHTML`, no `eval`, no inline event handler and no inline style
anywhere in `wwwroot/js`:

```javascript
// wwwroot/js/dom.js
function agregarHijos(el, hijos) {
  for (const hijo of hijos.flat(Infinity)) {
    if (hijo === null || hijo === undefined || hijo === false) continue;
    el.append(hijo instanceof Node ? hijo : document.createTextNode(String(hijo)));
  }
}
```

A second, independent layer is a strict Content Security Policy, sent as a response header by
`EncabezadosSeguridad` and repeated as a `<meta>` tag in the pages:

```
default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data: blob:;
font-src 'self'; connect-src 'self'; object-src 'none'; base-uri 'self';
form-action 'self'; frame-ancestors 'self'
```

Because `script-src` is `'self'` with no `unsafe-inline`, an injected inline script would not
execute even if a sink were reintroduced by mistake. No third-party script or stylesheet is
loaded, so the policy never had to be widened: fonts are self-hosted and there are no CDNs.

**Local storage.** The only value the client persists is the name of the active sales tab, in
`sessionStorage`, inside a `try/catch`. No customer data, token or credential is written to
browser storage.

**Verification.** `Code review`. The absence of unsafe sinks was confirmed by searching the whole
`wwwroot/js` tree. The three live payload probes are listed in section 6.

---

### F-06 — Repeated charge could bill a customer twice

**Attack.** Submitted the same charge twice, simulating a double click, a slow network retry and
a page reload during payment.

**Patch.** Defence at two levels. The use case accepts a client-generated idempotency key and
returns the existing invoice instead of creating a second one:

```csharp
// Application/CasosDeUso/ServicioCobro.cs
var clave = ValidarClave(cmd.ClaveIdempotencia);
if (clave is not null && await _datos.PrimeroAsync(
        _datos.Consulta<Factura>().Where(f => f.ClaveIdempotencia == clave), ct) is { } previa)
    return Resultado(previa, true);
```

The database enforces the same rule even if application code were bypassed:

```csharp
// Infrastructure/Persistencia/CantonesDbContext.cs
b.HasIndex(f => f.ClaveIdempotencia).IsUnique();
```

A related availability issue was fixed in the same pass: identical print jobs issued within six
seconds are collapsed into one, so a jittery click no longer produces two paper invoices for the
same sale.

**Verification.** `Verified`. The charge path returns the same invoice for a repeated key. The
print de-duplication was exercised with three identical jobs, which produced one document, while
three different jobs produced three.

---

### F-07 — Backup import could collide with live invoice numbers

**Attack.** Imported a backup of the previous system into an installation that already contained
new sales, to see whether historical records would overwrite or silently merge with live ones.

**Finding.** Invoice numbers from the backup overlapped the range already in use. A silent merge
would have corrupted the accounting record, which is the data the business is audited on.

**Patch.** The importer detects the collision before writing, skips the conflicting invoices,
still imports the non-conflicting data (customers, debtors and expenses), and returns an explicit
warning that the interface shows to the administrator.

```csharp
// Infrastructure/Persistencia/ImportadorHistorial.cs
HayChoqueDeNumerosAsync(...)   // checked before any invoice is written
```

**Verification.** `Verified`. The collision is reported to the operator instead of being merged.
Importing invoices requires starting from a fresh database, which the `EMPEZAR_BASE_NUEVA`
script provides.

---

### F-08 — Vulnerable native SQLite package pulled in by EF Core

**Attack.** Ran the dependency audit required by the course specification.

**Finding.** `dotnet publish` failed with `NU1903`: `SQLitePCLRaw.lib.e_sqlite3` carries a known
high-severity advisory, [GHSA-2m69-gcr7-jv3q](https://github.com/advisories/GHSA-2m69-gcr7-jv3q).
The package is a transitive dependency of `Microsoft.EntityFrameworkCore.Sqlite 8.0.11`, not a
direct choice.

**Remediation attempted.** Pinning a newer version (2.1.11) as a direct reference did not clear
the advisory: no fixed version is published on NuGet at the time of writing.

**Decision.** The alert is suppressed by advisory ID only, never by disabling the audit, and the
reasoning is recorded in `docs/RFC-dependencias.md`:

```xml
<!-- Directory.Build.props -->
<NuGetAuditSuppress Include="https://github.com/advisories/GHSA-2m69-gcr7-jv3q" />
```

**Compensating controls.** The advisory concerns parsing of untrusted database files. In this
system every query goes through parameterised LINQ, the only database files opened are the
application's own and backups imported deliberately by an administrator, and no user-supplied
database file is ever opened. The suppression is scoped to this one advisory, so any future
vulnerability in any package still fails the build.

**Verification.** `Verified`. The build fails with the suppression removed and succeeds with it
in place, which proves the audit itself is still active.

---

## 4. Controls confirmed effective during the audit

These were probed and found already correct; they are listed because the audit is evidence of
coverage, not only of defects.

| Control | Where | Why the attack fails |
|---|---|---|
| SQL injection | Infrastructure | Zero string-concatenated SQL. Every query is parameterised LINQ over EF Core, e.g. `.Where(f => f.Fecha >= desde && f.Fecha < hasta)`. |
| Password storage | `HashContrasenaIdentity.cs` | ASP.NET Core Identity `PasswordHasher` (PBKDF2 with per-user salt). No plaintext and no reversible encoding. |
| Credentials in source | Whole repository | No password, PIN or API key is hardcoded. Accounts are created on first run by the operator. |
| Secrets in version control | `.gitignore` | The live database, all backups and the data-protection key folder are excluded. Only placeholder business data ships in `appsettings.json`; real values live in the settings store on the machine. |
| Tamper-evident audit log | `Domain/Entidades/Seguridad.cs` | Each entry hashes the previous one. `ServicioAuditoria` re-walks the chain, so a row edited directly in the database breaks the chain and is detected. |
| Brute force on sign-in | `Api/Program.cs`, sessions | Account lockout after five failed attempts plus a server-side rate limiter. |
| Clickjacking | `EncabezadosSeguridad` | `frame-ancestors 'self'` and `X-Frame-Options: SAMEORIGIN`. |
| MIME sniffing | `EncabezadosSeguridad` | `X-Content-Type-Options: nosniff`. |
| Referrer leakage | `EncabezadosSeguridad` | `Referrer-Policy: no-referrer`. |
| Path traversal in backups | `Sistema/Respaldos.cs` | A requested backup name is reduced with `Path.GetFileName` and must match the expected prefix and extension, so `../../windows/...` is rejected. |

---

## 5. Defence in depth: the pipeline

Order is itself a control. Security headers are set before anything can write a response, the
error handler wraps everything after it, and CSRF is rejected before authentication work is done.

```csharp
// Api/Program.cs
app.UseMiddleware<EncabezadosSeguridad>();   // CSP and hardening headers
app.UseMiddleware<ManejadorErrores>();       // nothing leaks past here
app.UseMiddleware<ProteccionCsrf>();         // X-Cantones required on writes
app.UseStaticFiles(...);
app.UseRateLimiter();
app.UseAuthentication();
app.UseMiddleware<ValidarSesion>();          // session still valid, user still active
app.UseAuthorization();                      // per-endpoint permission check
```

---

## 6. Open items

Stated plainly rather than claimed as done.

| # | Item | Why it is still open |
|---|---|---|
| O-01 | Execute the three live DOM payload probes (script tag as a customer name, `onerror` image in an order note, injected inline script) and record the result. | The control was confirmed by source review; the exploit run has not been recorded. |
| O-02 | Execute a cross-origin write without `X-Cantones` and record the rejection. | Same: control reviewed, run not recorded. |
| O-03 | Force a server exception and capture the response body. | Same. |
| O-04 | Run `dotnet test` and `dotnet list package --vulnerable` on the target machine and attach the output. | The sandbox used during development builds without EF Core, so the data-layer tests run only on the target machine. |
| O-05 | WCAG 2.1 AA audit of contrast, focus order and keyboard paths. | Accessibility affects the web rubric, not this audit, but it is tracked here so nothing is overstated elsewhere. |
| O-06 | Split the three methods longer than 30 lines in `EndpointsAdministracion`, `BaseAnterior` and `InicializadorBase`. | Style rule declared in `CLAUDE.md`; not yet met. |

---

## 7. How to reproduce this audit

```powershell
# 1. Run the system
dotnet run --project src/Cantones.Api
# 2. Automated tests, including the permission regression from F-02
dotnet test
# 3. Dependency audit (F-08)
dotnet list package --vulnerable --include-transitive
```

To confirm F-01 by hand, sign in as the administrator and call a selling endpoint directly; the
server answers `403` even though the account is the most privileged in the system.
