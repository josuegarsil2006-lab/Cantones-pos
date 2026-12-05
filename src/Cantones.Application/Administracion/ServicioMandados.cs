#nullable enable
using Cantones.Application.Interfaces;
using Cantones.Application.Seguridad;
using Cantones.Domain;
using Cantones.Domain.Entidades;

namespace Cantones.Application.Administracion;

public sealed record MovimientoMandadoDto(DateTime Fecha, string Tipo, decimal Monto, string? Nota, string Usuario);

public sealed record MandadoDto(int Id, string Nombre, decimal Saldo, string? Nota, DateTime Fecha, DateTime UltimoMovimiento,
    bool Pagado, DateTime? FechaPago, IReadOnlyList<MovimientoMandadoDto> Movimientos);

public sealed record ListaMandadosDto(IReadOnlyList<MandadoDto> Mandados, decimal TotalDebido, int Personas);

public sealed record MandadoCmd(string? Nombre, decimal Monto, string? Nota, AutorizacionCmd? Autorizacion);

/// <summary>
/// Mandados / morosos: quién le debe al negocio ("Juan el mandado debe C$ 300").
/// Cada cambio pide el PIN de gerencia (si no lo hace un gerente) y queda en la bitácora.
/// </summary>
public sealed class ServicioMandados
{
    private readonly IDatos _datos;
    private readonly IUnidadDeTrabajo _uow;
    private readonly IReloj _reloj;
    private readonly ServicioAutorizaciones _autorizaciones;
    private readonly ServicioAuditoria _auditoria;
    private readonly IEventos _eventos;

    public ServicioMandados(IDatos datos, IUnidadDeTrabajo uow, IReloj reloj, ServicioAutorizaciones autorizaciones,
        ServicioAuditoria auditoria, IEventos eventos)
    {
        _datos = datos;
        _uow = uow;
        _reloj = reloj;
        _autorizaciones = autorizaciones;
        _auditoria = auditoria;
        _eventos = eventos;
    }

    public async Task<ListaMandadosDto> ListarAsync(bool incluirPagados, ContextoUsuario quien, CancellationToken ct)
    {
        quien.Exigir(Permiso.VerVentas);
        var q = _datos.Consulta<Mandado>();
        if (!incluirPagados) q = q.Where(m => m.Saldo > 0);
        var lista = await _datos.ListaAsync(q, ct);
        var dtos = lista.OrderByDescending(m => m.Saldo > 0).ThenByDescending(m => m.UltimoMovimiento).Select(ADto).ToList();
        return new ListaMandadosDto(dtos, lista.Sum(m => m.Saldo), lista.Count(m => m.Saldo > 0));
    }

    public async Task<MandadoDto> CrearAsync(MandadoCmd cmd, ContextoUsuario quien, CancellationToken ct)
    {
        var nombre = (cmd.Nombre ?? "").Trim();
        var autorizo = await _autorizaciones.ExigirAsync(quien, Permiso.Mandados, cmd.Autorizacion, $"anotar que {nombre} debe", ct);
        var existente = (await _datos.ListaAsync(_datos.Consulta<Mandado>().Where(m => m.Saldo > 0), ct))
            .FirstOrDefault(m => m.Nombre.Equals(nombre, StringComparison.OrdinalIgnoreCase));
        if (existente is not null) return await Mover(existente.Id, cmd, TipoMovimientoMandado.Cargo, quien, autorizo, ct);
        var m = Mandado.Crear(nombre, cmd.Monto, cmd.Nota, autorizo, _reloj.Ahora);
        _datos.Agregar(m);
        await _uow.GuardarCambiosAsync(ct);
        await Auditar(quien, "Anotar deuda", m, cmd.Monto, autorizo, ct);
        return ADto(m);
    }

    public async Task<MandadoDto> SumarAsync(int id, MandadoCmd cmd, ContextoUsuario quien, CancellationToken ct)
    {
        var autorizo = await _autorizaciones.ExigirAsync(quien, Permiso.Mandados, cmd.Autorizacion, "sumar a una deuda", ct);
        return await Mover(id, cmd, TipoMovimientoMandado.Cargo, quien, autorizo, ct);
    }

    public async Task<MandadoDto> AbonarAsync(int id, MandadoCmd cmd, ContextoUsuario quien, CancellationToken ct)
    {
        var autorizo = await _autorizaciones.ExigirAsync(quien, Permiso.Mandados, cmd.Autorizacion, "recibir un abono", ct);
        return await Mover(id, cmd, TipoMovimientoMandado.Abono, quien, autorizo, ct);
    }

    public async Task<MandadoDto> PagarTodoAsync(int id, MandadoCmd cmd, ContextoUsuario quien, CancellationToken ct)
    {
        var autorizo = await _autorizaciones.ExigirAsync(quien, Permiso.Mandados, cmd.Autorizacion, "marcar una deuda como pagada", ct);
        var m = await Buscar(id, ct);
        var monto = m.Saldo;
        m.PagarTodo(autorizo, _reloj.Ahora);
        await _uow.GuardarCambiosAsync(ct);
        await Auditar(quien, "Pagó todo", m, monto, autorizo, ct);
        return ADto(m);
    }

    private async Task<MandadoDto> Mover(int id, MandadoCmd cmd, TipoMovimientoMandado tipo, ContextoUsuario quien, string autorizo, CancellationToken ct)
    {
        var m = await Buscar(id, ct);
        if (tipo == TipoMovimientoMandado.Cargo) m.Sumar(cmd.Monto, cmd.Nota, autorizo, _reloj.Ahora);
        else m.Abonar(cmd.Monto, cmd.Nota, autorizo, _reloj.Ahora);
        await _uow.GuardarCambiosAsync(ct);
        await Auditar(quien, tipo == TipoMovimientoMandado.Cargo ? "Sumar deuda" : "Abono", m, cmd.Monto, autorizo, ct);
        return ADto(m);
    }

    private async Task Auditar(ContextoUsuario quien, string accion, Mandado m, decimal monto, string autorizo, CancellationToken ct)
    {
        await _auditoria.RegistrarAsync(quien, "Mandados", accion, $"{m.Nombre}: C${monto:N2} · ahora debe C${m.Saldo:N2}",
            $"Autorizó: {autorizo}", NivelAuditoria.Advertencia, ct);
        _eventos.Publicar("mandados");
    }

    private async Task<Mandado> Buscar(int id, CancellationToken ct) =>
        await _datos.PrimeroAsync(_datos.Consulta<Mandado>().Where(m => m.Id == id), ct) ?? throw new ErrorDeNegocio("Esa persona ya no está en la lista.");

    private static MandadoDto ADto(Mandado m) => new(m.Id, m.Nombre, m.Saldo, m.Nota, m.Fecha,
        m.UltimoMovimiento, m.Pagado, m.FechaPago,
        m.Movimientos.OrderByDescending(x => x.Fecha).Select(x => new MovimientoMandadoDto(x.Fecha, x.Tipo == TipoMovimientoMandado.Cargo ? "Debe" : "Abonó",
            x.Monto, x.Nota, x.Usuario)).ToList());
}
