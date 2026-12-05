#nullable enable
using System.Security.Claims;
using Cantones.Application.CasosDeUso;
using Cantones.Application.Seguridad;
using Cantones.Domain;
using Cantones.Infrastructure.Sistema;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Caching.Memory;

namespace Cantones.Api.Seguridad;

/// <summary>Encabezados de seguridad en todas las respuestas (CSP estricta: nada de scripts en línea).</summary>
public sealed class EncabezadosSeguridad
{
    private const string Csp = "default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data: blob:; " +
        "font-src 'self'; connect-src 'self'; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'self'";

    private readonly RequestDelegate _siguiente;
    public EncabezadosSeguridad(RequestDelegate siguiente) => _siguiente = siguiente;

    public Task InvokeAsync(HttpContext ctx)
    {
        var h = ctx.Response.Headers;
        h["Content-Security-Policy"] = Csp;
        h["X-Content-Type-Options"] = "nosniff";
        h["X-Frame-Options"] = "SAMEORIGIN";
        h["Referrer-Policy"] = "no-referrer";
        h["Cross-Origin-Opener-Policy"] = "same-origin";
        h["Cross-Origin-Resource-Policy"] = "same-origin";
        h["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(), payment=()";
        if (ctx.Request.IsHttps) h["Strict-Transport-Security"] = "max-age=31536000";
        if (ctx.Request.Path.StartsWithSegments("/api")) h["Cache-Control"] = "no-store";
        return _siguiente(ctx);
    }
}

/// <summary>
/// Defensa CSRF: toda petición que cambia datos debe traer el encabezado X-Cantones.
/// Otro sitio no puede ponerlo sin permiso CORS, y la cookie además es SameSite=Strict.
/// </summary>
public sealed class ProteccionCsrf
{
    public const string Encabezado = "X-Cantones";
    private readonly RequestDelegate _siguiente;
    public ProteccionCsrf(RequestDelegate siguiente) => _siguiente = siguiente;

    public async Task InvokeAsync(HttpContext ctx)
    {
        var cambia = !HttpMethods.IsGet(ctx.Request.Method) && !HttpMethods.IsHead(ctx.Request.Method);
        if (cambia && ctx.Request.Path.StartsWithSegments("/api") && ctx.Request.Headers[Encabezado] != "1")
        {
            ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
            await ctx.Response.WriteAsJsonAsync(new { error = "Solicitud rechazada." });
            return;
        }
        await _siguiente(ctx);
    }
}

/// <summary>
/// En cada petición revisa en la base que la sesión siga abierta, que el usuario siga activo y que no haya cambiado
/// su contraseña o sus permisos. Si algo cambió, lo saca al instante (no hay que esperar a que venza la cookie).
/// </summary>
public sealed class ValidarSesion
{
    private readonly RequestDelegate _siguiente;
    public ValidarSesion(RequestDelegate siguiente) => _siguiente = siguiente;

    public async Task InvokeAsync(HttpContext ctx, ServicioSesiones sesiones, IMemoryCache cache)
    {
        if (ctx.User.Identity?.IsAuthenticated != true) { await _siguiente(ctx); return; }
        var token = ctx.User.FindFirstValue(Sesion.ClaimSesion) ?? "";
        var sello = ctx.User.FindFirstValue(Sesion.ClaimSello) ?? "";
        var clave = "ses:" + token;
        if (!cache.TryGetValue(clave, out ContextoUsuario? c))
        {
            c = await sesiones.ValidarAsync(token, sello, ctx.Ip(), ctx.RequestAborted);
            if (c is not null) cache.Set(clave, c, TimeSpan.FromSeconds(5));
        }
        if (c is null)
        {
            await ctx.SignOutAsync(Sesion.Esquema);
            if (ctx.Request.Path.StartsWithSegments("/api/auth/estado") || ctx.Request.Path.StartsWithSegments("/api/auth/login")) { await _siguiente(ctx); return; }
            ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await ctx.Response.WriteAsJsonAsync(new { error = "Tu sesión se cerró. Volvé a ingresar." });
            return;
        }
        ctx.PonerContexto(c with { Ip = ctx.Ip() });
        await TocarAsync(ctx, sesiones, cache, token);
        await _siguiente(ctx);
    }

    /// <summary>Guarda qué pantalla usa cada equipo, como máximo una vez por minuto.</summary>
    private static async Task TocarAsync(HttpContext ctx, ServicioSesiones sesiones, IMemoryCache cache, string token)
    {
        var modulo = ctx.Request.Headers["X-Modulo"].ToString();
        var clave = "toque:" + token + modulo;
        if (cache.TryGetValue(clave, out _)) return;
        cache.Set(clave, true, TimeSpan.FromSeconds(60));
        await sesiones.TocarAsync(token, modulo, ctx.Request.Headers["X-Equipo"].ToString(), ctx.RequestAborted);
    }
}

/// <summary>Traduce errores a respuestas claras en español; los inesperados se registran sin mostrar detalles internos.</summary>
public sealed class ManejadorErrores
{
    private readonly RequestDelegate _siguiente;
    private readonly ILogger<ManejadorErrores> _log;
    private readonly RegistroErrores _errores;

    public ManejadorErrores(RequestDelegate siguiente, ILogger<ManejadorErrores> log, RegistroErrores errores)
    {
        _siguiente = siguiente;
        _log = log;
        _errores = errores;
    }

    public async Task InvokeAsync(HttpContext ctx)
    {
        try
        {
            await _siguiente(ctx);
        }
        catch (ErrorDeNegocio e) { await Responder(ctx, StatusCodes.Status400BadRequest, new { error = e.Message }); }
        catch (ErrorDePermiso e) { await Responder(ctx, StatusCodes.Status403Forbidden, new { error = e.Message }); }
        catch (ErrorDeAutorizacion e) { await Responder(ctx, StatusCodes.Status428PreconditionRequired, new { error = e.Message, autorizacion = true, accion = e.Accion, permiso = e.Permiso.ToString() }); }
        catch (UnauthorizedAccessException) { await Responder(ctx, StatusCodes.Status401Unauthorized, new { error = "Tu sesión se cerró. Volvé a ingresar." }); }
        catch (BadHttpRequestException) { await Responder(ctx, StatusCodes.Status400BadRequest, new { error = "Los datos enviados no son válidos." }); }
        catch (OperationCanceledException) when (ctx.RequestAborted.IsCancellationRequested) { }
        catch (Exception e) when (!ctx.Response.HasStarted)
        {
            _log.LogError(e, "Error no controlado en {Ruta}", ctx.Request.Path);
            _errores.Agregar(DateTime.Now, $"{ctx.Request.Method} {ctx.Request.Path}", e.GetType().Name + ": " + e.Message);
            await Responder(ctx, StatusCodes.Status500InternalServerError, new { error = "Ocurrió un error. Intentá de nuevo." });
        }
    }

    private static Task Responder(HttpContext ctx, int codigo, object cuerpo)
    {
        if (ctx.Response.HasStarted) return Task.CompletedTask;
        ctx.Response.Clear();
        ctx.Response.StatusCode = codigo;
        return ctx.Response.WriteAsJsonAsync(cuerpo);
    }
}
