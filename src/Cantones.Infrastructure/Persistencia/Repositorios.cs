#nullable enable
using Cantones.Application.Interfaces;
using Cantones.Domain;
using Cantones.Domain.Entidades;
using Microsoft.EntityFrameworkCore;

namespace Cantones.Infrastructure.Persistencia;

internal sealed class UnidadDeTrabajoEf : IUnidadDeTrabajo
{
    private readonly CantonesDbContext _db;
    public UnidadDeTrabajoEf(CantonesDbContext db) => _db = db;
    public Task GuardarCambiosAsync(CancellationToken ct) => _db.SaveChangesAsync(ct);
}

internal sealed class RepositorioProductosEf : IRepositorioProductos
{
    private readonly CantonesDbContext _db;
    public RepositorioProductosEf(CantonesDbContext db) => _db = db;

    public async Task<IReadOnlyList<Producto>> ListarDisponiblesAsync(CancellationToken ct) =>
        await _db.Productos.AsNoTracking().Where(p => p.Disponible).OrderBy(p => p.Id).ToListAsync(ct);

    public Task<Producto?> ObtenerAsync(int id, CancellationToken ct) =>
        _db.Productos.FirstOrDefaultAsync(p => p.Id == id, ct);

    public async Task<IReadOnlyList<string>> CategoriasOrdenadasAsync(CancellationToken ct) =>
        await _db.Categorias.AsNoTracking().OrderBy(c => c.Orden).Select(c => c.Nombre).ToListAsync(ct);
}

internal sealed class RepositorioMesasEf : IRepositorioMesas
{
    private readonly CantonesDbContext _db;
    public RepositorioMesasEf(CantonesDbContext db) => _db = db;

    public async Task<IReadOnlyList<Mesa>> ListarAsync(CancellationToken ct) =>
        await _db.Mesas.AsNoTracking().OrderBy(m => m.Numero).ToListAsync(ct);

    public Task<bool> ExisteAsync(int numero, CancellationToken ct) => _db.Mesas.AnyAsync(m => m.Numero == numero, ct);
}

internal sealed class RepositorioPedidosEf : IRepositorioPedidos
{
    private readonly CantonesDbContext _db;
    public RepositorioPedidosEf(CantonesDbContext db) => _db = db;

    public async Task<IReadOnlyList<Pedido>> ListarAbiertosAsync(CancellationToken ct) =>
        await _db.Pedidos.Include(p => p.Items).Where(p => p.Estado == EstadoPedido.Abierto).ToListAsync(ct);

    public Task<Pedido?> ObtenerAsync(int id, CancellationToken ct) =>
        _db.Pedidos.Include(p => p.Items).FirstOrDefaultAsync(p => p.Id == id, ct);

    public Task<Pedido?> ObtenerAbiertoDeMesaAsync(int numeroMesa, CancellationToken ct) =>
        _db.Pedidos.Include(p => p.Items).FirstOrDefaultAsync(
            p => p.Estado == EstadoPedido.Abierto && p.Tipo == TipoOrden.Mesa && p.NumeroMesa == numeroMesa, ct);

    public async Task<int> SiguienteNumeroAsync(TipoOrden tipo, DateOnly dia, CancellationToken ct)
    {
        var desde = dia.ToDateTime(TimeOnly.MinValue);
        var hasta = desde.AddDays(1);
        var usados = await _db.Pedidos.CountAsync(p => p.Tipo == tipo && p.AbiertoEn >= desde && p.AbiertoEn < hasta, ct);
        return usados + 1;
    }

    public void Agregar(Pedido pedido) => _db.Pedidos.Add(pedido);
}

internal sealed class RepositorioFacturasEf : IRepositorioFacturas
{
    private readonly CantonesDbContext _db;
    public RepositorioFacturasEf(CantonesDbContext db) => _db = db;

    public Task<Factura?> ObtenerAsync(int id, CancellationToken ct) =>
        _db.Facturas.AsNoTracking().Include(f => f.Items).FirstOrDefaultAsync(f => f.Id == id, ct);

    public async Task<IReadOnlyList<Factura>> ListarDelDiaAsync(DateOnly dia, CancellationToken ct)
    {
        var desde = dia.ToDateTime(TimeOnly.MinValue);
        var hasta = desde.AddDays(1);
        return await _db.Facturas.AsNoTracking().Where(f => f.Fecha >= desde && f.Fecha < hasta).ToListAsync(ct);
    }

    public void Agregar(Factura factura) => _db.Facturas.Add(factura);
}

internal sealed class RepositorioUsuariosEf : IRepositorioUsuarios
{
    private readonly CantonesDbContext _db;
    public RepositorioUsuariosEf(CantonesDbContext db) => _db = db;

    public Task<Usuario?> BuscarPorNombreAsync(string nombreUsuario, CancellationToken ct) =>
        _db.Usuarios.FirstOrDefaultAsync(u => u.NombreUsuario == nombreUsuario, ct);

    public Task<Usuario?> ObtenerAsync(int id, CancellationToken ct) => _db.Usuarios.FirstOrDefaultAsync(u => u.Id == id, ct);

    public Task<bool> HayUsuariosAsync(CancellationToken ct) => _db.Usuarios.AnyAsync(ct);

    public void Agregar(Usuario usuario) => _db.Usuarios.Add(usuario);
}
