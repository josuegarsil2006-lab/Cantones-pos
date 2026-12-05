#nullable enable
using Cantones.Application.Interfaces;
using Cantones.Application.Semilla;
using Cantones.Domain;
using Cantones.Domain.Entidades;

namespace Cantones.Infrastructure.Memoria;

/// <summary>
/// Almacén en memoria para el modo demostración y las pruebas. Se borra al cerrar el programa.
/// La base real es SQLite (carpeta Persistencia).
/// </summary>
public sealed class AlmacenMemoria
{
    internal readonly object Candado = new();
    internal List<Producto> Productos { get; } = new();
    internal List<Categoria> Categorias { get; } = new();
    internal List<Mesa> Mesas { get; } = new();
    internal List<Pedido> Pedidos { get; } = new();
    internal List<Factura> Facturas { get; } = new();
    internal List<Usuario> Usuarios { get; } = new();
    private readonly Dictionary<string, int> _ultimos = new();
    private readonly Dictionary<Type, System.Collections.IList> _otras = new();

    /// <summary>La lista de cualquier tipo: las de siempre o una nueva para entidades de la Fase 1.</summary>
    internal List<T> Lista<T>() where T : class
    {
        System.Collections.IList lista = typeof(T).Name switch
        {
            nameof(Producto) => Productos, nameof(Categoria) => Categorias, nameof(Mesa) => Mesas,
            nameof(Pedido) => Pedidos, nameof(Factura) => Facturas, nameof(Usuario) => Usuarios,
            _ => _otras.TryGetValue(typeof(T), out var l) ? l : (_otras[typeof(T)] = new List<T>()),
        };
        return (List<T>)lista;
    }

    /// <summary>Un contador por tabla, igual que en SQLite (Factura 00001, 00002…).</summary>
    internal int SiguienteId(string tabla = "general")
    {
        _ultimos[tabla] = _ultimos.GetValueOrDefault(tabla) + 1;
        return _ultimos[tabla];
    }

    public void Sembrar(MenuInicial menu)
    {
        lock (Candado)
        {
            foreach (var c in menu.CrearCategorias()) { c.FijarId(SiguienteId("categorias")); Categorias.Add(c); }
            foreach (var p in menu.CrearProductos()) { p.FijarId(SiguienteId("productos")); Productos.Add(p); }
            foreach (var m in menu.CrearMesas()) { m.FijarId(SiguienteId("mesas")); Mesas.Add(m); }
        }
    }

    internal void AsignarIdentificadores()
    {
        foreach (var p in Pedidos) p.FijarIdentificadores(p.Id == 0 ? SiguienteId("pedidos") : p.Id, () => SiguienteId("items"));
        foreach (var f in Facturas.Where(f => f.Id == 0)) f.FijarId(SiguienteId("facturas"));
        foreach (var u in Usuarios.Where(u => u.Id == 0)) u.FijarId(SiguienteId("usuarios"));
        foreach (var p in Productos.Where(p => p.Id == 0)) p.FijarId(SiguienteId("productos"));
        foreach (var c in Categorias.Where(c => c.Id == 0)) c.FijarId(SiguienteId("categorias"));
        foreach (var (tipo, lista) in _otras)
            foreach (var e in lista.OfType<Entidad>()) AsignarEntidad(e, tipo.Name);
    }

    private void AsignarEntidad(Entidad e, string tabla)
    {
        if (e.Id == 0)
        {
            e.FijarId(SiguienteId(tabla));
            e.DespuesDeId();
        }
        foreach (var h in e.Hijas().Where(h => h.Id == 0)) h.FijarId(SiguienteId(tabla + ".hijas"));
        e.DespuesDeId();
    }
}

internal sealed class UnidadDeTrabajoMemoria : IUnidadDeTrabajo
{
    private readonly AlmacenMemoria _almacen;
    public UnidadDeTrabajoMemoria(AlmacenMemoria almacen) => _almacen = almacen;

    public Task GuardarCambiosAsync(CancellationToken ct)
    {
        lock (_almacen.Candado) _almacen.AsignarIdentificadores();
        return Task.CompletedTask;
    }
}

internal sealed class RepositorioProductosMemoria : IRepositorioProductos
{
    private readonly AlmacenMemoria _a;
    public RepositorioProductosMemoria(AlmacenMemoria a) => _a = a;

    public Task<IReadOnlyList<Producto>> ListarDisponiblesAsync(CancellationToken ct)
    {
        lock (_a.Candado) return Task.FromResult<IReadOnlyList<Producto>>(_a.Productos.Where(p => p.Disponible).ToList());
    }

    public Task<Producto?> ObtenerAsync(int id, CancellationToken ct)
    {
        lock (_a.Candado) return Task.FromResult(_a.Productos.FirstOrDefault(p => p.Id == id));
    }

    public Task<IReadOnlyList<string>> CategoriasOrdenadasAsync(CancellationToken ct)
    {
        lock (_a.Candado) return Task.FromResult<IReadOnlyList<string>>(_a.Categorias.OrderBy(c => c.Orden).Select(c => c.Nombre).ToList());
    }
}

internal sealed class RepositorioMesasMemoria : IRepositorioMesas
{
    private readonly AlmacenMemoria _a;
    public RepositorioMesasMemoria(AlmacenMemoria a) => _a = a;

    public Task<IReadOnlyList<Mesa>> ListarAsync(CancellationToken ct)
    {
        lock (_a.Candado) return Task.FromResult<IReadOnlyList<Mesa>>(_a.Mesas.ToList());
    }

    public Task<bool> ExisteAsync(int numero, CancellationToken ct)
    {
        lock (_a.Candado) return Task.FromResult(_a.Mesas.Any(m => m.Numero == numero));
    }
}

internal sealed class RepositorioPedidosMemoria : IRepositorioPedidos
{
    private readonly AlmacenMemoria _a;
    public RepositorioPedidosMemoria(AlmacenMemoria a) => _a = a;

    public Task<IReadOnlyList<Pedido>> ListarAbiertosAsync(CancellationToken ct)
    {
        lock (_a.Candado) return Task.FromResult<IReadOnlyList<Pedido>>(_a.Pedidos.Where(p => p.Estado == EstadoPedido.Abierto).ToList());
    }

    public Task<Pedido?> ObtenerAsync(int id, CancellationToken ct)
    {
        lock (_a.Candado) return Task.FromResult(_a.Pedidos.FirstOrDefault(p => p.Id == id));
    }

    public Task<Pedido?> ObtenerAbiertoDeMesaAsync(int numeroMesa, CancellationToken ct)
    {
        lock (_a.Candado)
            return Task.FromResult(_a.Pedidos.FirstOrDefault(p => p.Estado == EstadoPedido.Abierto && p.Tipo == TipoOrden.Mesa && p.NumeroMesa == numeroMesa));
    }

    public Task<int> SiguienteNumeroAsync(TipoOrden tipo, DateOnly dia, CancellationToken ct)
    {
        lock (_a.Candado)
            return Task.FromResult(_a.Pedidos.Count(p => p.Tipo == tipo && DateOnly.FromDateTime(p.AbiertoEn) == dia) + 1);
    }

    public void Agregar(Pedido pedido)
    {
        lock (_a.Candado) _a.Pedidos.Add(pedido);
    }
}

internal sealed class RepositorioFacturasMemoria : IRepositorioFacturas
{
    private readonly AlmacenMemoria _a;
    public RepositorioFacturasMemoria(AlmacenMemoria a) => _a = a;

    public Task<Factura?> ObtenerAsync(int id, CancellationToken ct)
    {
        lock (_a.Candado) return Task.FromResult(_a.Facturas.FirstOrDefault(f => f.Id == id));
    }

    public Task<IReadOnlyList<Factura>> ListarDelDiaAsync(DateOnly dia, CancellationToken ct)
    {
        lock (_a.Candado)
            return Task.FromResult<IReadOnlyList<Factura>>(_a.Facturas.Where(f => DateOnly.FromDateTime(f.Fecha) == dia).ToList());
    }

    public void Agregar(Factura factura)
    {
        lock (_a.Candado) _a.Facturas.Add(factura);
    }
}

internal sealed class RepositorioUsuariosMemoria : IRepositorioUsuarios
{
    private readonly AlmacenMemoria _a;
    public RepositorioUsuariosMemoria(AlmacenMemoria a) => _a = a;

    public Task<Usuario?> BuscarPorNombreAsync(string nombreUsuario, CancellationToken ct)
    {
        lock (_a.Candado) return Task.FromResult(_a.Usuarios.FirstOrDefault(u => u.NombreUsuario == nombreUsuario));
    }

    public Task<Usuario?> ObtenerAsync(int id, CancellationToken ct)
    {
        lock (_a.Candado) return Task.FromResult(_a.Usuarios.FirstOrDefault(u => u.Id == id));
    }

    public Task<bool> HayUsuariosAsync(CancellationToken ct)
    {
        lock (_a.Candado) return Task.FromResult(_a.Usuarios.Count > 0);
    }

    public void Agregar(Usuario usuario)
    {
        lock (_a.Candado) _a.Usuarios.Add(usuario);
    }
}
