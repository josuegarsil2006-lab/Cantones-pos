#nullable enable
using Cantones.Application.Interfaces;
using Cantones.Application.Panel;
using Cantones.Application.Seguridad;
using Cantones.Domain;
using Cantones.Domain.Entidades;

namespace Cantones.Application.Administracion;

public sealed record ProductoVendido(string Nombre, int Cantidad, decimal Monto);

public sealed record ReporteDto(DateTime Desde, DateTime Hasta, decimal Vendido, int Facturas, decimal TicketPromedio, decimal Descuentos,
    decimal Envios, int Anuladas, decimal MontoAnulado, decimal Pendiente, decimal Gastos,
    IReadOnlyList<PuntoSerie> PorDia, IReadOnlyList<PuntoSerie> PorHora, IReadOnlyList<Porcion> Metodos, IReadOnlyList<Porcion> Tipos,
    IReadOnlyList<Porcion> Categorias, IReadOnlyList<Porcion> Empleados, IReadOnlyList<ProductoVendido> Productos,
    bool Cuadra, string MensajeCuadre, int CantidadEnvios = 0, IReadOnlyList<PuntoSerie>? EnviosPorDia = null, IReadOnlyList<Porcion>? EnviosPorZona = null);

/// <summary>
/// Reportes de cualquier período. Todo sale de las mismas facturas, por eso cada gráfico suma lo mismo que "Vendido":
/// el pastel de pagos incluye lo fiado como porción, y el sistema lo comprueba ("cuadra").
/// </summary>
public sealed class ServicioReportes
{
    private readonly IDatos _datos;

    public ServicioReportes(IDatos datos) => _datos = datos;

    public async Task<ReporteDto> GenerarAsync(DateTime desde, DateTime hasta, ContextoUsuario quien, CancellationToken ct)
    {
        quien.Exigir(Permiso.VerEstadisticas);
        var d = desde.Date;
        var h = hasta.Date.AddDays(1);
        if (h <= d) throw new ErrorDeNegocio("La fecha final debe ser después de la inicial.");
        if ((h - d).TotalDays > 400) throw new ErrorDeNegocio("Elegí un período de máximo un año.");
        var todas = await _datos.ListaAsync(_datos.Consulta<Factura>().Where(f => f.Fecha >= d && f.Fecha < h), ct);
        var gastos = await _datos.ListaAsync(_datos.Consulta<Gasto>().Where(g => g.Fecha >= d && g.Fecha < h), ct);
        var productos = await _datos.ListaAsync(_datos.Consulta<Producto>(), ct);
        var vig = todas.Where(f => !f.Anulada).ToList();
        var vendido = vig.Sum(f => f.Venta);
        var metodos = ServicioInicio.Metodos(vig);
        var (cuadra, mensaje) = Cuadre(vendido, metodos);
        return new ReporteDto(d, h.AddDays(-1), vendido, vig.Count, vig.Count == 0 ? 0 : Dinero.Redondear(vendido / vig.Count),
            vig.Sum(f => f.Descuento), vig.Sum(f => f.CostoEnvio), todas.Count - vig.Count, todas.Where(f => f.Anulada).Sum(f => f.Venta),
            vig.Where(f => f.EsPendiente).Sum(f => f.Venta), gastos.Sum(g => g.Monto), PorDia(vig, d, h), PorHora(vig), metodos,
            ServicioInicio.Tipos(vig), Categorias(vig, productos), Empleados(vig), TopProductos(vig), cuadra, mensaje,
            vig.Count(f => f.CostoEnvio > 0), EnviosPorDia(vig, d, h), EnviosPorRepartidor(vig));
    }

    private static (bool, string) Cuadre(decimal vendido, IReadOnlyList<Porcion> metodos)
    {
        var suma = Dinero.Redondear(metodos.Sum(m => m.Valor));
        return suma == Dinero.Redondear(vendido)
            ? (true, $"Cuadra: las formas de pago suman C${suma:N2}, igual que lo vendido (sin envíos).")
            : (false, $"No cuadra: las formas de pago suman C${suma:N2} y lo vendido es C${vendido:N2}. Revisá las facturas del período.");
    }

    /// <summary>Por día si el período es corto; por mes si es largo.</summary>
    private static List<PuntoSerie> PorDia(List<Factura> vig, DateTime d, DateTime h)
    {
        if ((h - d).TotalDays > 62)
            return vig.GroupBy(f => new DateTime(f.Fecha.Year, f.Fecha.Month, 1)).OrderBy(g => g.Key)
                .Select(g => new PuntoSerie(g.Key.ToString("MMM yyyy", new System.Globalization.CultureInfo("es-NI")), g.Sum(f => f.Venta), null)).ToList();
        var dias = new List<PuntoSerie>();
        for (var x = d; x < h; x = x.AddDays(1))
            dias.Add(new PuntoSerie(x.ToString("dd/MM"), vig.Where(f => f.Fecha.Date == x).Sum(f => f.Venta), null));
        return dias;
    }

    private static List<PuntoSerie> PorHora(List<Factura> vig) => Enumerable.Range(8, 15)
        .Select(hr => new PuntoSerie(hr == 12 ? "12p" : hr > 12 ? $"{hr - 12}p" : $"{hr}a", vig.Where(f => f.Fecha.Hour == hr).Sum(f => f.Venta), null)).ToList();

    /// <summary>Por categoría, buscando el plato por nombre (precio de lista, antes de descuentos). Los envíos van como su propia porción.</summary>
    private static List<Porcion> Categorias(List<Factura> vig, List<Producto> productos)
    {
        var mapa = productos.GroupBy(p => p.Nombre).ToDictionary(g => g.Key, g => g.First().Categoria);
        var lista = vig.SelectMany(f => f.Items).GroupBy(i => mapa.GetValueOrDefault(i.Nombre) is { Length: > 0 } c ? c : "Otros")
            .Select(g => new Porcion(g.Key, g.Sum(i => i.Subtotal))).OrderByDescending(p => p.Valor).ToList();
        return lista;
    }

    /// <summary>Lo que se cobró de envío: va para el motorista, no es venta. Se muestra aparte.</summary>
    private static List<PuntoSerie> EnviosPorDia(List<Factura> vig, DateTime d, DateTime h)
    {
        var lista = new List<PuntoSerie>();
        for (var x = d.Date; x < h.Date; x = x.AddDays(1))
            lista.Add(new PuntoSerie(x.ToString("dd/MM"), vig.Where(f => f.Fecha.Date == x).Sum(f => f.CostoEnvio), null));
        return lista;
    }

    private static List<Porcion> EnviosPorRepartidor(List<Factura> vig) => vig.Where(f => f.CostoEnvio > 0)
        .GroupBy(f => string.IsNullOrWhiteSpace(f.Entrega?.Repartidor) ? "Sin repartidor" : f.Entrega!.Repartidor!)
        .Select(g => new Porcion(g.Key, g.Sum(f => f.CostoEnvio))).OrderByDescending(p => p.Valor).ToList();

    private static List<Porcion> Empleados(List<Factura> vig) => vig.GroupBy(f => string.IsNullOrWhiteSpace(f.NombreEmpleado) ? "Sin nombre" : f.NombreEmpleado)
        .Select(g => new Porcion(g.Key, g.Sum(f => f.Venta))).OrderByDescending(p => p.Valor).ToList();

    private static List<ProductoVendido> TopProductos(List<Factura> vig) => vig.SelectMany(f => f.Items).GroupBy(i => i.Nombre)
        .Select(g => new ProductoVendido(g.Key, g.Sum(i => i.Cantidad), g.Sum(i => i.Subtotal)))
        .OrderByDescending(p => p.Cantidad).ThenByDescending(p => p.Monto).Take(25).ToList();
}
