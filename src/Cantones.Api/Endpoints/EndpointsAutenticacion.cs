#nullable enable
using Cantones.Api.Seguridad;
using Cantones.Application.CasosDeUso;
using Cantones.Application.Dtos;
using Cantones.Application.Seguridad;
using Microsoft.AspNetCore.Authentication;

namespace Cantones.Api.Endpoints;

public sealed record LoginCmd(string Usuario, string Contrasena);
public sealed record PinCmd(string Pin);

public static class EndpointsAutenticacion
{
    public static void Mapear(WebApplication app)
    {
        var g = app.MapGroup("/api/auth");
        g.MapGet("/estado", EstadoAsync);
        g.MapPost("/configuracion-inicial", ConfigurarAsync).RequireRateLimiting("login");
        g.MapPost("/login", IniciarAsync).RequireRateLimiting("login");
        g.MapPost("/logout", SalirAsync);
        var yo = g.MapGroup("/yo").RequireAuthorization();
        yo.MapGet("", async (HttpContext ctx, ServicioAutenticacion s, CancellationToken ct) =>
            await s.PerfilAsync(ctx.Contexto().Id, ct) is { } p ? Results.Ok(p) : Results.Unauthorized());
        yo.MapPost("/contrasena", async (CambiarContrasenaCmd cmd, HttpContext ctx, ServicioUsuarios s, CancellationToken ct) =>
        {
            await s.CambiarMiContrasenaAsync(cmd, ctx.Contexto(), ct);
            await ctx.SignOutAsync(Sesion.Esquema);
            return Results.Ok(new { ok = true });
        }).RequireRateLimiting("login");
        yo.MapPost("/pin", async (PinCmd cmd, HttpContext ctx, ServicioUsuarios s, CancellationToken ct) =>
        {
            await s.DefinirPinAsync(ctx.Contexto().Id, cmd.Pin, ctx.Contexto(), ct);
            return Results.Ok(new { ok = true });
        });
    }

    private static async Task<IResult> EstadoAsync(HttpContext ctx, ServicioAutenticacion s, CancellationToken ct)
    {
        var autenticado = ctx.Items.ContainsKey("cantones.contexto");
        var perfil = autenticado ? await s.PerfilAsync(ctx.Contexto().Id, ct) : null;
        return Results.Ok(new { necesitaConfiguracion = await s.NecesitaConfiguracionInicialAsync(ct), usuario = perfil });
    }

    private static async Task<IResult> IniciarAsync(LoginCmd cmd, ServicioAutenticacion s, HttpContext ctx, CancellationToken ct)
    {
        var r = await s.IniciarSesionAsync(cmd.Usuario, cmd.Contrasena, ctx.Ip(), ctx.Request.Headers.UserAgent.ToString(), ct);
        var u = r.Usuario;
        await ctx.SignInAsync(Sesion.Esquema, Sesion.CrearPrincipal(u.Id, u.NombreUsuario, u.NombreCompleto, u.Rol, r.Token, r.Sello));
        return Results.Ok(await s.PerfilAsync(u.Id, ct));
    }

    private static async Task<IResult> SalirAsync(HttpContext ctx, ServicioSesiones s, CancellationToken ct)
    {
        if (ctx.Items.ContainsKey("cantones.contexto") && ctx.Contexto().SesionToken is { } token) await s.CerrarPropiaAsync(token, ct);
        await ctx.SignOutAsync(Sesion.Esquema);
        return Results.Ok();
    }

    private static async Task<IResult> ConfigurarAsync(ConfiguracionInicialCmd cmd, ServicioAutenticacion s, CancellationToken ct)
    {
        await s.ConfigurarInicioAsync(cmd, ct);
        return Results.Ok(new { ok = true });
    }
}
