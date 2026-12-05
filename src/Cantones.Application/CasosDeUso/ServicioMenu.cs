#nullable enable
using Cantones.Application.Dtos;
using Cantones.Application.Interfaces;
using Cantones.Domain.Servicios;

namespace Cantones.Application.CasosDeUso;

public sealed class ServicioMenu
{
    private readonly IRepositorioProductos _productos;
    private readonly IDatos _datos;
    private readonly IReloj _reloj;

    public ServicioMenu(IRepositorioProductos productos, IDatos datos, IReloj reloj)
    {
        _productos = productos;
        _datos = datos;
        _reloj = reloj;
    }

    public async Task<MenuDto> ObtenerAsync(CancellationToken ct)
    {
        var productos = await _productos.ListarDisponiblesAsync(ct);
        var categorias = await _productos.CategoriasOrdenadasAsync(ct);
        var usadas = productos.Select(p => p.Categoria).Distinct().ToHashSet();
        var ordenadas = categorias.Where(usadas.Contains).Concat(usadas.Except(categorias).OrderBy(c => c)).ToList();
        var grupos = AgrupadorDeTamanos.Agrupar(productos)
            .OrderBy(g => ordenadas.IndexOf(g.Categoria)).ThenBy(g => g.PrecioDesde).ToList();
        var planos = productos.OrderBy(p => ordenadas.IndexOf(p.Categoria)).ThenByDescending(p => p.EsOferta).ThenBy(p => p.Precio).ThenBy(p => p.Nombre)
            .Select(p => new ProductoMenuDto(p.Id, p.Nombre, p.Precio, p.Categoria, p.FotoRuta, p.ListaModificadores, p.EsOferta, p.DescripcionOferta)).ToList();
        return new MenuDto(ordenadas, grupos, planos, await MasVendidosAsync(productos, ct));
    }

    /// <summary>Los 40 platos más vendidos de los últimos 30 días (para la tarjeta "Más vendido").</summary>
    private async Task<IReadOnlyList<int>> MasVendidosAsync(IReadOnlyList<Domain.Entidades.Producto> productos, CancellationToken ct)
    {
        var desde = _reloj.Ahora.Date.AddDays(-30);
        var facturas = await _datos.ListaAsync(_datos.Consulta<Domain.Entidades.Factura>().Where(f => f.Fecha >= desde && !f.Anulada), ct);
        var porNombre = productos.GroupBy(p => p.Nombre).ToDictionary(g => g.Key, g => g.First().Id);
        return facturas.SelectMany(f => f.Items).GroupBy(i => i.Nombre).OrderByDescending(g => g.Sum(i => i.Cantidad))
            .Where(g => porNombre.ContainsKey(g.Key)).Select(g => porNombre[g.Key]).Take(40).ToList();
    }
}
