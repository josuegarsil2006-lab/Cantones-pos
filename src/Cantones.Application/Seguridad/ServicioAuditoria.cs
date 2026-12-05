#nullable enable
using Cantones.Application.Interfaces;
using Cantones.Domain;
using Cantones.Domain.Entidades;

namespace Cantones.Application.Seguridad;

public sealed record RegistroAuditoriaDto(int Id, DateTime Fecha, string Usuario, string Modulo, string Accion,
    string Descripcion, string? Detalle, string Ip, NivelAuditoria Nivel);

public sealed record PaginaDto<T>(IReadOnlyList<T> Elementos, int Total, int Pagina, int PorPagina);

public sealed record FiltroBitacora(string? Texto, string? Usuario, string? Modulo, NivelAuditoria? Nivel,
    DateTime? Desde, DateTime? Hasta, int Pagina = 1, int PorPagina = 50);

public sealed record VerificacionCadena(bool Integra, int Revisados, int? PrimerRegistroAlterado, string Mensaje);

/// <summary>
/// Bitácora inalterable: no hay forma de borrar ni editar registros desde el sistema, y cada uno
/// lleva la huella del anterior para detectar cambios hechos por fuera.
/// </summary>
public sealed class ServicioAuditoria
{
    private static readonly SemaphoreSlim Turno = new(1, 1);
    private readonly IDatos _datos;
    private readonly IUnidadDeTrabajo _uow;
    private readonly IReloj _reloj;
    private readonly IEventos _eventos;

    public ServicioAuditoria(IDatos datos, IUnidadDeTrabajo uow, IReloj reloj, IEventos eventos)
    {
        _datos = datos;
        _uow = uow;
        _reloj = reloj;
        _eventos = eventos;
    }

    public async Task RegistrarAsync(ContextoUsuario quien, string modulo, string accion, string descripcion,
        string? detalle, NivelAuditoria nivel, CancellationToken ct)
    {
        await Turno.WaitAsync(ct);
        try
        {
            var ultimo = await _datos.PrimeroAsync(_datos.Consulta<RegistroAuditoria>().OrderByDescending(r => r.Id), ct);
            var registro = RegistroAuditoria.Crear(_reloj.Ahora, quien.Id == 0 ? null : quien.Id, quien.NombreUsuario,
                modulo, accion, Recortar(descripcion, 400), detalle is null ? null : Recortar(detalle, 4000), quien.Ip, nivel,
                ultimo?.Hash ?? "INICIO");
            _datos.Agregar(registro);
            await _uow.GuardarCambiosAsync(ct);
        }
        finally
        {
            Turno.Release();
        }
        if (nivel != NivelAuditoria.Info) _eventos.Publicar("alerta", new { modulo, accion, descripcion, usuario = quien.NombreCompleto });
    }

    public async Task<PaginaDto<RegistroAuditoriaDto>> BuscarAsync(FiltroBitacora f, ContextoUsuario quien, CancellationToken ct)
    {
        quien.Exigir(Permiso.VerBitacora);
        var q = Filtrar(_datos.Consulta<RegistroAuditoria>(), f);
        var total = await _datos.ContarAsync(q, ct);
        var porPagina = Math.Clamp(f.PorPagina, 10, 200);
        var pagina = Math.Max(1, f.Pagina);
        var lista = await _datos.ListaAsync(q.OrderByDescending(r => r.Id).Skip((pagina - 1) * porPagina).Take(porPagina), ct);
        return new PaginaDto<RegistroAuditoriaDto>(lista.Select(r => new RegistroAuditoriaDto(r.Id, r.Fecha, r.Usuario, r.Modulo,
            r.Accion, r.Descripcion, r.Detalle, r.Ip, r.Nivel)).ToList(), total, pagina, porPagina);
    }

    private static IQueryable<RegistroAuditoria> Filtrar(IQueryable<RegistroAuditoria> q, FiltroBitacora f)
    {
        if (!string.IsNullOrWhiteSpace(f.Usuario)) q = q.Where(r => r.Usuario == f.Usuario);
        if (!string.IsNullOrWhiteSpace(f.Modulo)) q = q.Where(r => r.Modulo == f.Modulo);
        if (f.Nivel is not null) q = q.Where(r => r.Nivel == f.Nivel);
        if (f.Desde is not null) q = q.Where(r => r.Fecha >= f.Desde);
        if (f.Hasta is not null) q = q.Where(r => r.Fecha < f.Hasta.Value.AddDays(1));
        if (!string.IsNullOrWhiteSpace(f.Texto))
        {
            var t = f.Texto.Trim();
            q = q.Where(r => r.Descripcion.Contains(t) || r.Accion.Contains(t) || r.Usuario.Contains(t));
        }
        return q;
    }

    /// <summary>Recorre toda la cadena y avisa si algún registro fue borrado o modificado por fuera.</summary>
    public async Task<VerificacionCadena> VerificarAsync(CancellationToken ct)
    {
        var todos = await _datos.ListaAsync(_datos.Consulta<RegistroAuditoria>().OrderBy(r => r.Id), ct);
        var anterior = "INICIO";
        foreach (var r in todos)
        {
            if (r.HashAnterior != anterior || r.CalcularHash() != r.Hash)
                return new VerificacionCadena(false, todos.Count, r.Id, $"El registro #{r.Id} o uno anterior fue alterado o borrado.");
            anterior = r.Hash;
        }
        return new VerificacionCadena(true, todos.Count, null, "La bitácora está íntegra.");
    }

    public async Task<IReadOnlyList<string>> ModulosAsync(CancellationToken ct) =>
        (await _datos.ListaAsync(_datos.Consulta<RegistroAuditoria>().Select(r => r.Modulo).Distinct(), ct)).OrderBy(m => m).ToList();

    private static string Recortar(string t, int max) => t.Length <= max ? t : t[..max];
}
