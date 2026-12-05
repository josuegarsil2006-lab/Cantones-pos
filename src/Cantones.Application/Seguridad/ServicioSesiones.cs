#nullable enable
using Cantones.Application.Ajustes;
using Cantones.Application.Interfaces;
using Cantones.Domain;
using Cantones.Domain.Entidades;

namespace Cantones.Application.Seguridad;

public sealed record SesionActivaDto(int Id, string Usuario, string Nombre, Rol Rol, string Ip, string Equipo,
    string? Modulo, DateTime Inicio, DateTime UltimaActividad, int MinutosInactivo, bool EsLaMia);

public sealed record IntentoFallidoDto(DateTime Fecha, string Usuario, string Ip, string Descripcion);

/// <summary>Sesiones por equipo: se validan en cada petición y se pueden cerrar a distancia.</summary>
public sealed class ServicioSesiones
{
    private readonly IDatos _datos;
    private readonly IUnidadDeTrabajo _uow;
    private readonly IReloj _reloj;
    private readonly AlmacenAjustes _ajustes;
    private readonly ServicioAuditoria _auditoria;

    public ServicioSesiones(IDatos datos, IUnidadDeTrabajo uow, IReloj reloj, AlmacenAjustes ajustes, ServicioAuditoria auditoria)
    {
        _datos = datos;
        _uow = uow;
        _reloj = reloj;
        _ajustes = ajustes;
        _auditoria = auditoria;
    }

    public async Task<SesionUsuario> AbrirAsync(Usuario u, string ip, string agente, CancellationToken ct)
    {
        var s = new SesionUsuario(u.Id, u.NombreUsuario, ip, agente, _reloj.Ahora);
        _datos.Agregar(s);
        await _uow.GuardarCambiosAsync(ct);
        return s;
    }

    /// <summary>Devuelve el contexto si la sesión sigue válida; null si fue cerrada, venció o el usuario cambió.</summary>
    public async Task<ContextoUsuario?> ValidarAsync(string token, string sello, string ip, CancellationToken ct)
    {
        var s = await _datos.PrimeroAsync(_datos.Consulta<SesionUsuario>().Where(x => x.Token == token), ct);
        if (s is null || !s.Activa) return null;
        var u = await _datos.PrimeroAsync(_datos.Consulta<Usuario>().Where(x => x.Id == s.UsuarioId), ct);
        var ahora = _reloj.Ahora;
        var motivo = MotivoInvalida(s, u, sello, ahora);
        if (motivo is not null)
        {
            s.Cerrar(ahora, motivo);
            await _uow.GuardarCambiosAsync(ct);
            return null;
        }
        return new ContextoUsuario(u!.Id, u.NombreUsuario, u.NombreCompleto, u.Rol, u.ListaPermisos, ip, token);
    }

    private string? MotivoInvalida(SesionUsuario s, Usuario? u, string sello, DateTime ahora)
    {
        var seg = _ajustes.Seguridad;
        if (u is null || !u.Activo) return "Usuario desactivado";
        if (u.SelloSeguridad != sello) return "Cambió la contraseña o los permisos";
        if (ahora - s.Inicio > TimeSpan.FromHours(seg.HorasSesion)) return "Sesión vencida";
        if (seg.MinutosInactividadCierre > 0 && ahora - s.UltimaActividad > TimeSpan.FromMinutes(seg.MinutosInactividadCierre))
            return "Cerrada por inactividad";
        return null;
    }

    /// <summary>Registra qué está haciendo el equipo (para "Actividad del sistema").</summary>
    public async Task TocarAsync(string token, string? modulo, string? equipo, CancellationToken ct)
    {
        var s = await _datos.PrimeroAsync(_datos.Consulta<SesionUsuario>().Where(x => x.Token == token), ct);
        if (s is null || !s.Activa) return;
        s.Tocar(_reloj.Ahora, modulo, equipo);
        await _uow.GuardarCambiosAsync(ct);
    }

    public async Task CerrarPropiaAsync(string token, CancellationToken ct)
    {
        var s = await _datos.PrimeroAsync(_datos.Consulta<SesionUsuario>().Where(x => x.Token == token), ct);
        if (s is null) return;
        s.Cerrar(_reloj.Ahora, "Cerró sesión");
        await _uow.GuardarCambiosAsync(ct);
    }

    public async Task<IReadOnlyList<SesionActivaDto>> ActivasAsync(ContextoUsuario quien, CancellationToken ct)
    {
        quien.Exigir(Permiso.VerBitacora);
        var sesiones = await _datos.ListaAsync(_datos.Consulta<SesionUsuario>().Where(s => s.CerradaEn == null), ct);
        var usuarios = (await _datos.ListaAsync(_datos.Consulta<Usuario>(), ct)).ToDictionary(u => u.Id);
        var ahora = _reloj.Ahora;
        return sesiones.Where(s => usuarios.ContainsKey(s.UsuarioId)).OrderByDescending(s => s.UltimaActividad)
            .Select(s => new SesionActivaDto(s.Id, s.NombreUsuario, usuarios[s.UsuarioId].NombreCompleto, usuarios[s.UsuarioId].Rol,
                s.Ip, s.Equipo ?? Navegador(s.Agente), s.Modulo, s.Inicio, s.UltimaActividad,
                (int)(ahora - s.UltimaActividad).TotalMinutes, s.Token == quien.SesionToken)).ToList();
    }

    public async Task CerrarAsync(int sesionId, ContextoUsuario quien, CancellationToken ct)
    {
        quien.Exigir(Permiso.GestionarUsuarios);
        var s = await _datos.PrimeroAsync(_datos.Consulta<SesionUsuario>().Where(x => x.Id == sesionId), ct)
            ?? throw new ErrorDeNegocio("Esa sesión no existe.");
        s.Cerrar(_reloj.Ahora, $"Cerrada por {quien.NombreUsuario}");
        await _uow.GuardarCambiosAsync(ct);
        await _auditoria.RegistrarAsync(quien, "Seguridad", "Cerrar sesión remota",
            $"Cerró la sesión de {s.NombreUsuario} ({s.Ip})", null, NivelAuditoria.Advertencia, ct);
    }

    public async Task<int> CerrarTodasDeAsync(int usuarioId, string motivo, CancellationToken ct)
    {
        var sesiones = await _datos.ListaAsync(_datos.Consulta<SesionUsuario>().Where(s => s.UsuarioId == usuarioId && s.CerradaEn == null), ct);
        foreach (var s in sesiones) s.Cerrar(_reloj.Ahora, motivo);
        await _uow.GuardarCambiosAsync(ct);
        return sesiones.Count;
    }

    public async Task<IReadOnlyList<IntentoFallidoDto>> IntentosFallidosAsync(ContextoUsuario quien, CancellationToken ct)
    {
        quien.Exigir(Permiso.VerBitacora);
        var desde = _reloj.Ahora.AddDays(-7);
        var lista = await _datos.ListaAsync(_datos.Consulta<RegistroAuditoria>()
            .Where(r => r.Accion == "Ingreso fallido" && r.Fecha >= desde).OrderByDescending(r => r.Id).Take(50), ct);
        return lista.Select(r => new IntentoFallidoDto(r.Fecha, r.Usuario, r.Ip, r.Descripcion)).ToList();
    }

    private static string Navegador(string agente)
    {
        var tel = agente.Contains("Mobile", StringComparison.OrdinalIgnoreCase) ? "Teléfono" : "Computadora";
        var nav = agente.Contains("Edg/") ? "Edge" : agente.Contains("Chrome") ? "Chrome" : agente.Contains("Firefox") ? "Firefox" :
            agente.Contains("Safari") ? "Safari" : "Navegador";
        return $"{tel} · {nav}";
    }
}
