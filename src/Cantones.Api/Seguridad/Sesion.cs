#nullable enable
using System.Security.Claims;
using Cantones.Application.Seguridad;
using Cantones.Domain;

namespace Cantones.Api.Seguridad;

public static class Sesion
{
    public const string Esquema = "CantonesCookie";
    public const string ClaimSesion = "sesion";
    public const string ClaimSello = "sello";
    private const string ClaveContexto = "cantones.contexto";

    public static ClaimsPrincipal CrearPrincipal(int id, string usuario, string nombre, Rol rol, string token, string sello)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, id.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            new(ClaimTypes.Name, nombre),
            new("usuario", usuario),
            new(ClaimTypes.Role, rol.ToString()),
            new(ClaimSesion, token),
            new(ClaimSello, sello),
        };
        return new ClaimsPrincipal(new ClaimsIdentity(claims, Esquema));
    }

    public static void PonerContexto(this HttpContext ctx, ContextoUsuario c) => ctx.Items[ClaveContexto] = c;

    /// <summary>El usuario validado contra la base en esta petición (permisos frescos, no los del navegador).</summary>
    public static ContextoUsuario Contexto(this HttpContext ctx) =>
        ctx.Items[ClaveContexto] as ContextoUsuario ?? throw new UnauthorizedAccessException();

    /// <summary>IP real del cliente (si está detrás del túnel, la que manda Cloudflare cuando se confía en el proxy).</summary>
    public static string Ip(this HttpContext ctx) => ctx.Connection.RemoteIpAddress?.ToString() ?? "desconocida";

    /// <summary>Filtro: la ruta exige este permiso (además de las validaciones de cada caso de uso).</summary>
    public static TBuilder Requiere<TBuilder>(this TBuilder b, Permiso permiso) where TBuilder : IEndpointConventionBuilder =>
        b.AddEndpointFilter(async (c, next) =>
        {
            c.HttpContext.Contexto().Exigir(permiso);
            return await next(c);
        });

    public static TBuilder RequiereAlguno<TBuilder>(this TBuilder b, params Permiso[] permisos) where TBuilder : IEndpointConventionBuilder =>
        b.AddEndpointFilter(async (c, next) =>
        {
            var u = c.HttpContext.Contexto();
            if (!permisos.Any(u.Tiene)) u.Exigir(permisos[0]);
            return await next(c);
        });
}
