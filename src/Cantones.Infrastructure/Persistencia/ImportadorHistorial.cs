#nullable enable
using Cantones.Application.Interfaces;
using Cantones.Domain;
using Cantones.Domain.Entidades;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Cantones.Infrastructure.Persistencia;

/// <summary>
/// Trae el historial del sistema anterior: facturas con su MISMO número, clientes de delivery, mandados y gastos.
/// La base vieja se abre en modo solo lectura (nunca se modifica). Si se corre dos veces, no duplica nada.
/// </summary>
internal sealed class ImportadorHistorial : IImportadorHistorial
{
    private const int Lote = 500;
    private readonly IServiceScopeFactory _alcances;
    private readonly OpcionesInfraestructura _op;

    public ImportadorHistorial(IServiceScopeFactory alcances, OpcionesInfraestructura op)
    {
        _alcances = alcances;
        _op = op;
    }

    public string? RutaPredeterminada => File.Exists(_op.BaseSistemaAnterior) ? _op.BaseSistemaAnterior : null;

    public async Task<ResultadoImportacion> ImportarAsync(string rutaBase, CancellationToken ct)
    {
        if (!File.Exists(rutaBase)) throw new ErrorDeNegocio("No se encontró la base del sistema anterior.");
        using var vieja = AbrirSoloLectura(rutaBase);
        var choque = await HayChoqueDeNumerosAsync(vieja, ct);
        var (nuevas, yaEstaban, total, primera, ultima, desde, hasta) = choque
            ? (0, 0, 0m, (int?)null, (int?)null, (DateTime?)null, (DateTime?)null)
            : await FacturasAsync(vieja, ct);
        var clientes = await ClientesAsync(vieja, ct);
        var mandados = await MandadosAsync(vieja, ct);
        var gastos = await GastosAsync(vieja, ct);
        var aviso = choque
            ? "Los clientes, morosos y gastos se trajeron. Las facturas NO: este sistema ya tiene ventas con números que chocan con las viejas. " +
              "Para traerlas, empezá con una base nueva (script empezar_base_nueva.ps1) y volvé a traer el historial antes de vender."
            : null;
        return new ResultadoImportacion(nuevas, yaEstaban, clientes, mandados, gastos, primera, ultima, total, desde, hasta, aviso);
    }

    /// <summary>
    /// Las facturas viejas conservan su número. Si en este sistema ya se vendió con números que chocan,
    /// las facturas no se mezclan (lo demás sí se trae).
    /// </summary>
    private async Task<bool> HayChoqueDeNumerosAsync(BaseAnteriorContext vieja, CancellationToken ct)
    {
        var maximo = await vieja.Facturas.MaxAsync(f => (int?)f.Id, ct) ?? 0;
        using var alcance = _alcances.CreateScope();
        var db = alcance.ServiceProvider.GetRequiredService<CantonesDbContext>();
        return await db.Facturas.AnyAsync(f => f.PedidoId != 0 && f.Id <= maximo, ct);
    }

    internal static BaseAnteriorContext AbrirSoloLectura(string ruta)
    {
        var cadena = new SqliteConnectionStringBuilder { DataSource = ruta, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString();
        return new BaseAnteriorContext(new DbContextOptionsBuilder<BaseAnteriorContext>().UseSqlite(cadena).Options);
    }

    private async Task<(int, int, decimal, int?, int?, DateTime?, DateTime?)> FacturasAsync(BaseAnteriorContext vieja, CancellationToken ct)
    {
        int nuevas = 0, yaEstaban = 0, ultimoId = 0;
        decimal total = 0;
        int? primera = null, ultima = null;
        DateTime? desde = null, hasta = null;
        while (true)
        {
            var lote = await vieja.Facturas.AsNoTracking().Where(f => f.Id > ultimoId && f.Fecha != null).OrderBy(f => f.Id).Take(Lote).ToListAsync(ct);
            if (lote.Count == 0) break;
            ultimoId = lote[^1].Id;
            var (n, y, convertidas) = await GuardarLoteAsync(vieja, lote, ct);
            nuevas += n;
            yaEstaban += y;
            total += convertidas.Where(f => !f.Anulada).Sum(f => f.Total);
            primera ??= lote[0].Id;
            ultima = ultimoId;
            desde ??= lote[0].Fecha;
            hasta = lote[^1].Fecha;
        }
        return (nuevas, yaEstaban, total, primera, ultima, desde, hasta);
    }

    private async Task<(int Nuevas, int YaEstaban, List<Factura> Convertidas)> GuardarLoteAsync(BaseAnteriorContext vieja, List<FacturaAnterior> lote, CancellationToken ct)
    {
        var ids = lote.Select(f => f.Id).ToList();
        var items = (await vieja.FacturaItems.AsNoTracking().Where(i => ids.Contains(i.FacturaId)).ToListAsync(ct))
            .GroupBy(i => i.FacturaId).ToDictionary(g => g.Key, g => g.OrderBy(i => i.Id).ToList());
        using var alcance = _alcances.CreateScope();
        var db = alcance.ServiceProvider.GetRequiredService<CantonesDbContext>();
        var existentes = (await db.Facturas.Where(f => ids.Contains(f.Id)).Select(f => f.Id).ToListAsync(ct)).ToHashSet();
        var convertidas = lote.Where(f => !existentes.Contains(f.Id))
            .Select(f => Factura.Importar(ConversionHistorial.Factura(f, items.GetValueOrDefault(f.Id) ?? new()))).ToList();
        db.Facturas.AddRange(convertidas);
        await db.SaveChangesAsync(ct);
        return (convertidas.Count, existentes.Count, convertidas);
    }

    private async Task<int> ClientesAsync(BaseAnteriorContext vieja, CancellationToken ct)
    {
        var viejos = await vieja.Clientes.AsNoTracking().Where(c => c.Nombre != null).ToListAsync(ct);
        using var alcance = _alcances.CreateScope();
        var db = alcance.ServiceProvider.GetRequiredService<CantonesDbContext>();
        var ya = (await db.Set<Cliente>().Select(c => new { c.Nombre, c.Telefono }).ToListAsync(ct))
            .Select(c => $"{c.Nombre}|{c.Telefono}".ToLowerInvariant()).ToHashSet();
        var nuevos = viejos.Where(c => c.Nombre!.Trim().Length >= 2)
            .Select(ConversionHistorial.Cliente).Where(c => ya.Add($"{c.Nombre}|{c.Telefono}".ToLowerInvariant())).ToList();
        db.Set<Cliente>().AddRange(nuevos);
        await db.SaveChangesAsync(ct);
        return nuevos.Count;
    }

    private async Task<int> MandadosAsync(BaseAnteriorContext vieja, CancellationToken ct)
    {
        var viejos = await vieja.Mandados.AsNoTracking().Where(m => m.Nombre != null && m.Monto > 0).ToListAsync(ct);
        using var alcance = _alcances.CreateScope();
        var db = alcance.ServiceProvider.GetRequiredService<CantonesDbContext>();
        var ya = (await db.Set<Mandado>().Select(m => new { m.Nombre, m.Fecha }).ToListAsync(ct)).Select(m => $"{m.Nombre}|{m.Fecha:O}").ToHashSet();
        var nuevos = viejos.Where(m => m.Nombre!.Trim().Length >= 2).Select(ConversionHistorial.Mandado)
            .Where(m => ya.Add($"{m.Nombre}|{m.Fecha:O}")).ToList();
        db.Set<Mandado>().AddRange(nuevos);
        await db.SaveChangesAsync(ct);
        return nuevos.Count;
    }

    private async Task<int> GastosAsync(BaseAnteriorContext vieja, CancellationToken ct)
    {
        var viejos = await vieja.Gastos.AsNoTracking().Where(g => g.Fecha != null && g.Concepto != null && g.Monto > 0).ToListAsync(ct);
        using var alcance = _alcances.CreateScope();
        var db = alcance.ServiceProvider.GetRequiredService<CantonesDbContext>();
        var ya = (await db.Set<Gasto>().Select(g => new { g.Fecha, g.Concepto, g.Monto }).ToListAsync(ct))
            .Select(g => $"{g.Fecha:O}|{g.Concepto}|{g.Monto}").ToHashSet();
        var nuevos = viejos.Where(g => g.Concepto!.Trim().Length >= 3).Select(ConversionHistorial.Gasto)
            .Where(g => ya.Add($"{g.Fecha:O}|{g.Concepto}|{g.Monto}")).ToList();
        db.Set<Gasto>().AddRange(nuevos);
        await db.SaveChangesAsync(ct);
        return nuevos.Count;
    }
}
