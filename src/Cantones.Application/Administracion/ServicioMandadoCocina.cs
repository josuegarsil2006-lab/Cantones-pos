#nullable enable
using Cantones.Application.Interfaces;
using Cantones.Application.Seguridad;
using Cantones.Domain;
using Cantones.Domain.Entidades;

namespace Cantones.Application.Administracion;

public sealed record EventoCocinaDto(int Id, DateTime Fecha, string Titulo, string? Cliente, IReadOnlyList<string> Lineas, int Unidades,
    decimal Monto, string Usuario, bool EsAgregado, string Tipo);

public sealed record DiaCocinaDto(DateTime Dia, int Envios, int Unidades, decimal Monto);

public sealed record PlatoMandadoDto(string Nombre, int Cantidad);

public sealed record MandadoCocinaDto(DateTime Desde, DateTime Hasta, IReadOnlyList<EventoCocinaDto> Eventos, int Envios, int Unidades, decimal Monto,
    IReadOnlyList<PlatoMandadoDto> Platos, IReadOnlyList<DiaCocinaDto> Dias);

/// <summary>"Mandado a cocina": todo lo que se mandó a cocina en el día, en orden, con quién y cuánto (como el sistema anterior).</summary>
public sealed class ServicioMandadoCocina
{
    private readonly IDatos _datos;
    private readonly IReloj _reloj;
    private readonly IUnidadDeTrabajo _uow;
    private readonly ServicioAuditoria _auditoria;

    public ServicioMandadoCocina(IDatos datos, IReloj reloj, IUnidadDeTrabajo uow, ServicioAuditoria auditoria)
    {
        _datos = datos;
        _reloj = reloj;
        _uow = uow;
        _auditoria = auditoria;
    }

    public async Task<MandadoCocinaDto> ConsultarAsync(DateTime? desde, DateTime? hasta, ContextoUsuario quien, CancellationToken ct)
    {
        quien.Exigir(Permiso.VerReportes);
        var d = (desde ?? _reloj.Ahora).Date;
        var h = (hasta ?? d).Date.AddDays(1);
        if (h <= d) throw new ErrorDeNegocio("La fecha final debe ser después de la inicial.");
        var lista = await _datos.ListaAsync(_datos.Consulta<EventoCocina>().Where(e => e.Fecha >= d && e.Fecha < h), ct);
        var dias = lista.GroupBy(e => e.Fecha.Date).OrderByDescending(g => g.Key)
            .Select(g => new DiaCocinaDto(g.Key, g.Count(), g.Sum(e => e.Unidades), g.Sum(e => e.Monto))).ToList();
        return new MandadoCocinaDto(d, h.AddDays(-1), lista.OrderByDescending(e => e.Fecha).Select(ADto).ToList(), lista.Count,
            lista.Sum(e => e.Unidades), lista.Sum(e => e.Monto), Platos(lista), dias);
    }

    /// <summary>Borra un envío que se mandó por error (queda en la bitácora).</summary>
    public async Task EliminarAsync(int id, ContextoUsuario quien, CancellationToken ct)
    {
        quien.Exigir(Permiso.VerBitacora);
        var e = await _datos.PrimeroAsync(_datos.Consulta<EventoCocina>().Where(x => x.Id == id), ct) ?? throw new ErrorDeNegocio("Ese envío ya no existe.");
        _datos.Quitar(e);
        await _uow.GuardarCambiosAsync(ct);
        await _auditoria.RegistrarAsync(quien, "Cocina", "Borrar envío a cocina", $"{e.Titulo} · {e.Fecha:dd/MM HH:mm} · C${e.Monto:N2}",
            e.Detalle.Replace('\n', ';'), NivelAuditoria.Advertencia, ct);
    }

    /// <summary>Suma por plato leyendo las líneas "2 x Alitas BBQ (6 pzs.) — sin cebolla".</summary>
    private static List<PlatoMandadoDto> Platos(IEnumerable<EventoCocina> eventos) => eventos
        .SelectMany(e => e.Detalle.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        .Select(l => System.Text.RegularExpressions.Regex.Match(l, @"^(\d+) x (.+?)(?: — .*)?$"))
        .Where(m => m.Success).GroupBy(m => m.Groups[2].Value)
        .Select(g => new PlatoMandadoDto(g.Key, g.Sum(m => int.Parse(m.Groups[1].Value)))).OrderByDescending(p => p.Cantidad).ToList();

    private static EventoCocinaDto ADto(EventoCocina e) => new(e.Id, e.Fecha, e.Titulo, e.NombreCliente,
        e.Detalle.Split('\n', StringSplitOptions.RemoveEmptyEntries), e.Unidades, e.Monto, e.Usuario, e.EsAgregado,
        e.Tipo switch { TipoOrden.Mesa => "Mesa", TipoOrden.Delivery => "Delivery", TipoOrden.ParaLlevar => "Para llevar", _ => "Venta rápida" });
}
