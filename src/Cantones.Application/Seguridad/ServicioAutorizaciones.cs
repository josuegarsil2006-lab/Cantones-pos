#nullable enable
using Cantones.Application.Interfaces;
using Cantones.Domain;
using Cantones.Domain.Entidades;

namespace Cantones.Application.Seguridad;

/// <summary>Autorización de otra persona (gerente) con su usuario y PIN, para acciones delicadas.</summary>
public sealed record AutorizacionCmd(int UsuarioId, string Pin);

public sealed record AutorizadorDto(int Id, string Nombre, string Cargo);

/// <summary>
/// Valida el PIN de quien autoriza. Cinco PIN equivocados bloquean ese PIN 10 minutos y quedan en la bitácora.
/// Si la persona que pide tiene el permiso, no necesita autorización.
/// </summary>
public sealed class ServicioAutorizaciones
{
    private readonly IDatos _datos;
    private readonly IUnidadDeTrabajo _uow;
    private readonly IServicioHash _hash;
    private readonly IReloj _reloj;
    private readonly ServicioAuditoria _auditoria;

    public ServicioAutorizaciones(IDatos datos, IUnidadDeTrabajo uow, IServicioHash hash, IReloj reloj, ServicioAuditoria auditoria)
    {
        _datos = datos;
        _uow = uow;
        _hash = hash;
        _reloj = reloj;
        _auditoria = auditoria;
    }

    /// <summary>Devuelve el nombre de quien autoriza (el mismo usuario si tiene el permiso).</summary>
    public async Task<string> ExigirAsync(ContextoUsuario quien, Permiso permiso, AutorizacionCmd? aut, string accion, CancellationToken ct)
    {
        if (quien.Tiene(permiso) && (aut is null || aut.UsuarioId == quien.Id)) return quien.NombreCompleto;
        if (aut is null) throw new ErrorDeAutorizacion(accion, permiso);
        var u = await _datos.PrimeroAsync(_datos.Consulta<Usuario>().Where(x => x.Id == aut.UsuarioId), ct);
        if (u is null || !u.Tiene(permiso) || !u.TienePin) throw new ErrorDeNegocio("Esa persona no puede autorizar esta acción.");
        if (u.PinBloqueado(_reloj.Ahora)) throw new ErrorDeNegocio("Ese PIN está bloqueado por intentos fallidos. Esperá 10 minutos.");
        if (!_hash.Verificar(u.HashPin!, aut.Pin ?? ""))
        {
            u.RegistrarPinFallido(_reloj.Ahora);
            await _uow.GuardarCambiosAsync(ct);
            await _auditoria.RegistrarAsync(quien, "Seguridad", "PIN incorrecto",
                $"{quien.NombreCompleto} intentó usar el PIN de {u.NombreCompleto} para: {accion}", null, NivelAuditoria.Critico, ct);
            throw new ErrorDeNegocio("PIN incorrecto.");
        }
        u.RegistrarPinCorrecto();
        await _uow.GuardarCambiosAsync(ct);
        return u.NombreCompleto;
    }

    /// <summary>Lista de personas que pueden autorizar un permiso (para el diálogo del PIN).</summary>
    public async Task<IReadOnlyList<AutorizadorDto>> AutorizadoresAsync(Permiso permiso, CancellationToken ct)
    {
        var usuarios = await _datos.ListaAsync(_datos.Consulta<Usuario>().Where(u => u.Activo && u.HashPin != null), ct);
        return usuarios.Where(u => u.Tiene(permiso)).OrderBy(u => u.NombreCompleto)
            .Select(u => new AutorizadorDto(u.Id, u.NombreCompleto, u.Cargo ?? u.Rol.ToString())).ToList();
    }
}

/// <summary>Error 428: hace falta que un gerente autorice. El navegador abre el diálogo del PIN.</summary>
public sealed class ErrorDeAutorizacion : Exception
{
    public ErrorDeAutorizacion(string accion, Permiso permiso) : base($"Esta acción necesita autorización: {accion}.")
    {
        Accion = accion;
        Permiso = permiso;
    }

    public string Accion { get; }
    public Permiso Permiso { get; }
}
