#nullable enable
using Cantones.Application.Ajustes;
using Cantones.Application.Dtos;
using Cantones.Application.Interfaces;
using Cantones.Application.Seguridad;
using Cantones.Domain;
using Cantones.Domain.Entidades;

namespace Cantones.Application.CasosDeUso;

public sealed record SesionIniciadaDto(UsuarioSesion Usuario, string Token, string Sello, IReadOnlyList<string> Permisos,
    bool DebeCambiarContrasena);

public sealed record PerfilDto(int Id, string NombreUsuario, string NombreCompleto, Rol Rol, string? Cargo,
    IReadOnlyList<string> Permisos, bool TienePin, bool DebeCambiarContrasena, string Tema, string PantallaInicial, string Letra = "normal");

public sealed class ServicioAutenticacion
{
    /// <summary>Un solo mensaje para usuario inexistente o contraseña mala: no se revela cuál falló.</summary>
    public const string MensajeCredenciales = "Usuario o contraseña incorrectos.";

    private readonly IRepositorioUsuarios _usuarios;
    private readonly IUnidadDeTrabajo _uow;
    private readonly IServicioHash _hash;
    private readonly IReloj _reloj;
    private readonly ServicioSesiones _sesiones;
    private readonly ServicioAuditoria _auditoria;
    private readonly AlmacenAjustes _ajustes;

    public ServicioAutenticacion(IRepositorioUsuarios usuarios, IUnidadDeTrabajo uow, IServicioHash hash, IReloj reloj,
        ServicioSesiones sesiones, ServicioAuditoria auditoria, AlmacenAjustes ajustes)
    {
        _usuarios = usuarios;
        _uow = uow;
        _hash = hash;
        _reloj = reloj;
        _sesiones = sesiones;
        _auditoria = auditoria;
        _ajustes = ajustes;
    }

    public async Task<bool> NecesitaConfiguracionInicialAsync(CancellationToken ct) => !await _usuarios.HayUsuariosAsync(ct);

    public async Task<SesionIniciadaDto> IniciarSesionAsync(string nombreUsuario, string contrasena, string ip, string agente, CancellationToken ct)
    {
        var limpio = (nombreUsuario ?? "").Trim().ToLowerInvariant();
        var usuario = await _usuarios.BuscarPorNombreAsync(limpio, ct);
        if (usuario is null || !usuario.Activo) await Rechazar(limpio, ip, "usuario inexistente o inactivo", ct);
        if (usuario!.EstaBloqueado(_reloj.Ahora))
            throw new ErrorDeNegocio($"Demasiados intentos. Esperá {_ajustes.Seguridad.MinutosBloqueo} minutos y volvé a intentar.");
        if (!_hash.Verificar(usuario.HashContrasena, contrasena ?? ""))
        {
            var s = _ajustes.Seguridad;
            usuario.RegistrarIntentoFallido(_reloj.Ahora, s.IntentosMaximos, TimeSpan.FromMinutes(s.MinutosBloqueo));
            await _uow.GuardarCambiosAsync(ct);
            await Rechazar(limpio, ip, usuario.EstaBloqueado(_reloj.Ahora) ? "contraseña incorrecta · usuario bloqueado" : "contraseña incorrecta", ct);
        }
        usuario.RegistrarIngreso(_reloj.Ahora);
        await _uow.GuardarCambiosAsync(ct);
        var sesion = await _sesiones.AbrirAsync(usuario, ip, agente, ct);
        var ctx = new ContextoUsuario(usuario.Id, usuario.NombreUsuario, usuario.NombreCompleto, usuario.Rol, usuario.ListaPermisos, ip, sesion.Token);
        await _auditoria.RegistrarAsync(ctx, "Seguridad", "Ingreso", $"{usuario.NombreCompleto} inició sesión", agente, NivelAuditoria.Info, ct);
        return new SesionIniciadaDto(ADto(usuario), sesion.Token, usuario.SelloSeguridad,
            Permisos.Lista(usuario.ListaPermisos).Select(p => p.ToString()).ToList(), usuario.DebeCambiarContrasena);
    }

    private async Task Rechazar(string usuario, string ip, string motivo, CancellationToken ct)
    {
        var anonimo = new ContextoUsuario(0, usuario.Length > 40 ? usuario[..40] : usuario, "Desconocido", Rol.Cajero, Permiso.Ninguno, ip, null);
        await _auditoria.RegistrarAsync(anonimo, "Seguridad", "Ingreso fallido", $"Intento fallido para «{anonimo.NombreUsuario}»: {motivo}",
            null, NivelAuditoria.Advertencia, ct);
        throw new ErrorDeNegocio(MensajeCredenciales);
    }

    public async Task<PerfilDto?> PerfilAsync(int id, CancellationToken ct)
    {
        var u = await _usuarios.ObtenerAsync(id, ct);
        if (u is null || !u.Activo) return null;
        var inicio = u.Rol switch { Rol.Cajero => "ventas", Rol.Gerente => "envivo", _ => "inicio" };
        return new PerfilDto(u.Id, u.NombreUsuario, u.NombreCompleto, u.Rol, u.Cargo,
            Permisos.Lista(u.ListaPermisos).Select(p => p.ToString()).ToList(), u.TienePin, u.DebeCambiarContrasena, _ajustes.Apariencia.Tema, inicio, _ajustes.Apariencia.TamanoLetra);
    }

    public async Task<UsuarioSesion?> ObtenerAsync(int id, CancellationToken ct)
    {
        var u = await _usuarios.ObtenerAsync(id, ct);
        return u is null || !u.Activo ? null : ADto(u);
    }

    /// <summary>Solo funciona cuando no existe ningún usuario: crea los tres paneles con contraseñas y PIN propios.</summary>
    public async Task ConfigurarInicioAsync(ConfiguracionInicialCmd cmd, CancellationToken ct)
    {
        if (await _usuarios.HayUsuariosAsync(ct)) throw new ErrorDeNegocio("El sistema ya está configurado.");
        var nombres = new[] { cmd.Administrador.NombreUsuario, cmd.Gerente.NombreUsuario, cmd.Cajero.NombreUsuario }
            .Select(n => (n ?? "").Trim().ToLowerInvariant()).ToList();
        if (nombres.Distinct().Count() != 3) throw new ErrorDeNegocio("Cada cuenta necesita un usuario distinto.");
        Crear(cmd.Administrador, Rol.Administrador, pinObligatorio: true);
        Crear(cmd.Gerente, Rol.Gerente, pinObligatorio: true);
        Crear(cmd.Cajero, Rol.Cajero, pinObligatorio: false);
        await _uow.GuardarCambiosAsync(ct);
        await _auditoria.RegistrarAsync(ContextoUsuario.Sistema, "Seguridad", "Primer arranque",
            "Se crearon las cuentas de Administrador, Gerente y Cajero", null, NivelAuditoria.Advertencia, ct);
    }

    private void Crear(UsuarioInicialCmd u, Rol rol, bool pinObligatorio)
    {
        ValidarContrasena(u.Contrasena);
        var usuario = new Usuario(u.NombreUsuario, u.NombreCompleto, rol, _hash.Hashear(u.Contrasena));
        usuario.MarcarCreado(_reloj.Ahora, debeCambiar: false);
        if (pinObligatorio || !string.IsNullOrWhiteSpace(u.Pin))
            usuario.DefinirPin(_hash.Hashear(ServicioUsuarios.ValidarPin(u.Pin)));
        _usuarios.Agregar(usuario);
    }

    public static void ValidarContrasena(string? contrasena)
    {
        if (string.IsNullOrEmpty(contrasena) || contrasena.Length < 8 || !contrasena.Any(char.IsDigit) || !contrasena.Any(char.IsLetter))
            throw new ErrorDeNegocio("La contraseña debe tener al menos 8 caracteres, con letras y números.");
    }

    private static UsuarioSesion ADto(Usuario u) => new(u.Id, u.NombreUsuario, u.NombreCompleto, u.Rol);
}
