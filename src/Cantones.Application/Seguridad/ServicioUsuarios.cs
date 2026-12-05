#nullable enable
using Cantones.Application.Ajustes;
using Cantones.Application.Interfaces;
using Cantones.Domain;
using Cantones.Domain.Entidades;

namespace Cantones.Application.Seguridad;

public sealed record UsuarioDto(int Id, string NombreUsuario, string NombreCompleto, Rol Rol, string? Cargo, string? Telefono,
    bool Activo, bool TienePin, bool Bloqueado, DateTime CreadoEn, DateTime? UltimoAcceso, IReadOnlyList<string> Permisos,
    bool DebeCambiarContrasena);

public sealed record PermisoDto(string Clave, string Nombre);

public sealed record CrearUsuarioCmd(string NombreUsuario, string NombreCompleto, Rol Rol, string? Cargo, string? Telefono,
    string ContrasenaTemporal, string? Pin);

public sealed record EditarUsuarioCmd(string NombreCompleto, Rol Rol, string? Cargo, string? Telefono, IReadOnlyList<string> Permisos);

public sealed record CambiarContrasenaCmd(string Actual, string Nueva);

/// <summary>Usuarios y permisos individuales. Todo cambio queda en la bitácora.</summary>
public sealed class ServicioUsuarios
{
    private readonly IDatos _datos;
    private readonly IUnidadDeTrabajo _uow;
    private readonly IServicioHash _hash;
    private readonly IReloj _reloj;
    private readonly ServicioAuditoria _auditoria;
    private readonly ServicioSesiones _sesiones;
    private readonly AlmacenAjustes _ajustes;

    public ServicioUsuarios(IDatos datos, IUnidadDeTrabajo uow, IServicioHash hash, IReloj reloj, ServicioAuditoria auditoria,
        ServicioSesiones sesiones, AlmacenAjustes ajustes)
    {
        _datos = datos;
        _uow = uow;
        _hash = hash;
        _reloj = reloj;
        _auditoria = auditoria;
        _sesiones = sesiones;
        _ajustes = ajustes;
    }

    public static IReadOnlyList<PermisoDto> CatalogoPermisos() =>
        Permisos.Nombres.Select(kv => new PermisoDto(kv.Key.ToString(), kv.Value)).ToList();

    public async Task<IReadOnlyList<UsuarioDto>> ListarAsync(ContextoUsuario quien, CancellationToken ct)
    {
        quien.Exigir(Permiso.GestionarUsuarios);
        var lista = await _datos.ListaAsync(_datos.Consulta<Usuario>(), ct);
        return lista.OrderBy(u => u.Rol).ThenBy(u => u.NombreCompleto).Select(ADto).ToList();
    }

    public async Task<UsuarioDto> CrearAsync(CrearUsuarioCmd cmd, ContextoUsuario quien, CancellationToken ct)
    {
        quien.Exigir(Permiso.GestionarUsuarios);
        ValidarContrasena(cmd.ContrasenaTemporal);
        var nombre = (cmd.NombreUsuario ?? "").Trim().ToLowerInvariant();
        if (await _datos.ContarAsync(_datos.Consulta<Usuario>().Where(u => u.NombreUsuario == nombre), ct) > 0)
            throw new ErrorDeNegocio("Ya existe un usuario con ese nombre.");
        var u = new Usuario(nombre, cmd.NombreCompleto, cmd.Rol, _hash.Hashear(cmd.ContrasenaTemporal));
        u.CambiarDatos(cmd.NombreCompleto, cmd.Cargo, cmd.Telefono);
        u.MarcarCreado(_reloj.Ahora, debeCambiar: true);
        if (!string.IsNullOrWhiteSpace(cmd.Pin)) u.DefinirPin(_hash.Hashear(ValidarPin(cmd.Pin)));
        _datos.Agregar(u);
        await _uow.GuardarCambiosAsync(ct);
        await _auditoria.RegistrarAsync(quien, "Usuarios", "Crear usuario", $"Creó a {u.NombreCompleto} ({u.NombreUsuario}) como {u.Rol}",
            null, NivelAuditoria.Advertencia, ct);
        return ADto(u);
    }

    public async Task<UsuarioDto> EditarAsync(int id, EditarUsuarioCmd cmd, ContextoUsuario quien, CancellationToken ct)
    {
        quien.Exigir(Permiso.GestionarUsuarios);
        var u = await Buscar(id, ct);
        var permisos = LeerPermisos(cmd.Permisos);
        ProtegerUltimoAdministrador(u, cmd.Rol, permisos, await AdministradoresActivosAsync(ct));
        var antes = string.Join(", ", Permisos.Lista(u.ListaPermisos));
        u.CambiarDatos(cmd.NombreCompleto, cmd.Cargo, cmd.Telefono);
        if (u.Rol != cmd.Rol || u.ListaPermisos != permisos) u.CambiarRolYPermisos(cmd.Rol, permisos);
        await _uow.GuardarCambiosAsync(ct);
        await _auditoria.RegistrarAsync(quien, "Usuarios", "Cambiar permisos", $"Editó a {u.NombreCompleto} ({u.Rol})",
            $"Antes: {antes} | Ahora: {string.Join(", ", Permisos.Lista(permisos))}", NivelAuditoria.Critico, ct);
        return ADto(u);
    }

    public async Task CambiarEstadoAsync(int id, bool activo, ContextoUsuario quien, CancellationToken ct)
    {
        quien.Exigir(Permiso.GestionarUsuarios);
        var u = await Buscar(id, ct);
        if (u.Id == quien.Id && !activo) throw new ErrorDeNegocio("No podés desactivar tu propio usuario.");
        if (!activo) ProtegerUltimoAdministrador(u, Rol.Cajero, Permiso.Ninguno, await AdministradoresActivosAsync(ct));
        u.CambiarEstado(activo);
        await _uow.GuardarCambiosAsync(ct);
        if (!activo) await _sesiones.CerrarTodasDeAsync(u.Id, "Usuario desactivado", ct);
        await _auditoria.RegistrarAsync(quien, "Usuarios", activo ? "Activar usuario" : "Desactivar usuario",
            $"{(activo ? "Activó" : "Desactivó")} a {u.NombreCompleto}", null, NivelAuditoria.Critico, ct);
    }

    public async Task RestablecerContrasenaAsync(int id, string temporal, ContextoUsuario quien, CancellationToken ct)
    {
        quien.Exigir(Permiso.GestionarUsuarios);
        ValidarContrasena(temporal);
        var u = await Buscar(id, ct);
        u.CambiarContrasena(_hash.Hashear(temporal), debeCambiar: true);
        await _uow.GuardarCambiosAsync(ct);
        await _sesiones.CerrarTodasDeAsync(u.Id, "Contraseña restablecida", ct);
        await _auditoria.RegistrarAsync(quien, "Usuarios", "Restablecer contraseña", $"Restableció la contraseña de {u.NombreCompleto}",
            null, NivelAuditoria.Critico, ct);
    }

    public async Task DefinirPinAsync(int id, string pin, ContextoUsuario quien, CancellationToken ct)
    {
        if (id != quien.Id) quien.Exigir(Permiso.GestionarUsuarios);
        var u = await Buscar(id, ct);
        u.DefinirPin(_hash.Hashear(ValidarPin(pin)));
        await _uow.GuardarCambiosAsync(ct);
        await _auditoria.RegistrarAsync(quien, "Usuarios", "Cambiar PIN", $"Cambió el PIN de autorización de {u.NombreCompleto}",
            null, NivelAuditoria.Advertencia, ct);
    }

    public async Task CambiarMiContrasenaAsync(CambiarContrasenaCmd cmd, ContextoUsuario quien, CancellationToken ct)
    {
        var u = await Buscar(quien.Id, ct);
        if (!_hash.Verificar(u.HashContrasena, cmd.Actual ?? "")) throw new ErrorDeNegocio("La contraseña actual no es correcta.");
        ValidarContrasena(cmd.Nueva);
        if (cmd.Nueva == cmd.Actual) throw new ErrorDeNegocio("La nueva contraseña debe ser distinta.");
        u.CambiarContrasena(_hash.Hashear(cmd.Nueva), debeCambiar: false);
        await _uow.GuardarCambiosAsync(ct);
        await _sesiones.CerrarTodasDeAsync(u.Id, "Cambió su contraseña", ct);
        await _auditoria.RegistrarAsync(quien, "Usuarios", "Cambiar contraseña", $"{u.NombreCompleto} cambió su contraseña",
            null, NivelAuditoria.Info, ct);
    }

    public void ValidarContrasena(string? c)
    {
        var s = _ajustes.Seguridad;
        if (string.IsNullOrEmpty(c) || c.Length < s.LongitudMinimaContrasena || !c.Any(char.IsDigit) || !c.Any(char.IsLetter))
            throw new ErrorDeNegocio($"La contraseña debe tener al menos {s.LongitudMinimaContrasena} caracteres, con letras y números.");
        if (s.ExigirMayuscula && !c.Any(char.IsUpper)) throw new ErrorDeNegocio("La contraseña debe tener al menos una mayúscula.");
        if (s.ExigirSimbolo && c.All(char.IsLetterOrDigit)) throw new ErrorDeNegocio("La contraseña debe tener al menos un símbolo.");
        if (c.Length > 128) throw new ErrorDeNegocio("La contraseña es demasiado larga.");
    }

    public static string ValidarPin(string? pin)
    {
        var p = (pin ?? "").Trim();
        if (p.Length is < 4 or > 8 || !p.All(char.IsDigit)) throw new ErrorDeNegocio("El PIN debe tener de 4 a 8 números.");
        if (p.Distinct().Count() == 1 || "0123456789".Contains(p) || "9876543210".Contains(p))
            throw new ErrorDeNegocio("Ese PIN es muy fácil de adivinar (no uses 0000, 1234…).");
        return p;
    }

    private async Task<int> AdministradoresActivosAsync(CancellationToken ct) =>
        (await _datos.ListaAsync(_datos.Consulta<Usuario>().Where(u => u.Activo), ct)).Count(u => u.Tiene(Permiso.GestionarUsuarios));

    private static void ProtegerUltimoAdministrador(Usuario u, Rol nuevoRol, Permiso nuevos, int administradores)
    {
        if (u.Tiene(Permiso.GestionarUsuarios) && !nuevos.HasFlag(Permiso.GestionarUsuarios) && administradores <= 1)
            throw new ErrorDeNegocio("Debe quedar al menos un usuario que pueda administrar usuarios.");
    }

    private static Permiso LeerPermisos(IReadOnlyList<string> claves)
    {
        var p = Permiso.Ninguno;
        foreach (var c in claves ?? Array.Empty<string>())
            p |= Enum.TryParse<Permiso>(c, out var x) && Permisos.Nombres.ContainsKey(x) ? x : throw new ErrorDeNegocio($"Permiso desconocido: {c}");
        return p;
    }

    private async Task<Usuario> Buscar(int id, CancellationToken ct) =>
        await _datos.PrimeroAsync(_datos.Consulta<Usuario>().Where(u => u.Id == id), ct) ?? throw new ErrorDeNegocio("Ese usuario no existe.");

    private UsuarioDto ADto(Usuario u) => new(u.Id, u.NombreUsuario, u.NombreCompleto, u.Rol, u.Cargo, u.Telefono, u.Activo, u.TienePin,
        u.EstaBloqueado(_reloj.Ahora), u.CreadoEn, u.UltimoAcceso, Permisos.Lista(u.ListaPermisos).Select(p => p.ToString()).ToList(),
        u.DebeCambiarContrasena);
}
