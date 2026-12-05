#nullable enable
using Cantones.Domain;

namespace Cantones.Application.Seguridad;

/// <summary>Quién hace la petición, con sus permisos leídos de la base en cada petición (no del navegador).</summary>
public sealed record ContextoUsuario(int Id, string NombreUsuario, string NombreCompleto, Rol Rol, Permiso Permisos,
    string Ip, string? SesionToken)
{
    public bool Tiene(Permiso p) => Permisos.HasFlag(p);

    public void Exigir(Permiso p)
    {
        if (!Tiene(p)) throw new ErrorDePermiso(Permisos_.Nombre(p));
    }

    public static ContextoUsuario Sistema => new(0, "sistema", "Sistema", Rol.Administrador, (Permiso)long.MaxValue, "local", null);
}

/// <summary>Error 403: la persona no tiene el permiso. El mensaje dice cuál falta.</summary>
public sealed class ErrorDePermiso : Exception
{
    public ErrorDePermiso(string permiso) : base($"No tenés permiso para: {permiso}.") { }
}

internal static class Permisos_
{
    public static string Nombre(Permiso p) => Domain.Permisos.Nombres.TryGetValue(p, out var n) ? n : p.ToString();
}
