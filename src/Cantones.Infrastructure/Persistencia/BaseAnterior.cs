#nullable enable
using Microsoft.EntityFrameworkCore;

namespace Cantones.Infrastructure.Persistencia;

// Tablas del sistema Python, mapeadas solo para leerlas (la base se abre en modo solo lectura).

internal sealed class CategoriaAnterior
{
    public int Id { get; set; }
    public string Nombre { get; set; } = "";
    public int? Orden { get; set; }
}

internal sealed class ProductoAnterior
{
    public int Id { get; set; }
    public string Nombre { get; set; } = "";
    public double Precio { get; set; }
    public string? Categoria { get; set; }
    public long? Disponible { get; set; }
    public string? ModificadoresDisponibles { get; set; }
    public string? NotaCocina { get; set; }
    public string? FotoRuta { get; set; }
    public bool? EsOferta { get; set; }
    public string? DescripcionOferta { get; set; }
}

internal sealed class MesaAnterior
{
    public int Id { get; set; }
    public string? Tipo { get; set; }
}

internal sealed class FacturaAnterior
{
    public int Id { get; set; }
    public DateTime? Fecha { get; set; }
    public string? NombreCliente { get; set; }
    public string? TipoOrden { get; set; }
    public string? MetodoPago { get; set; }
    public double? Subtotal { get; set; }
    public double? Descuento { get; set; }
    public double? Total { get; set; }
    public double? MontoRecibido { get; set; }
    public double? Cambio { get; set; }
    public double? PagoMontoUsd { get; set; }
    public double? PagoTipoCambio { get; set; }
    public string? BancoTransferencia { get; set; }
    public string? ReferenciaTransferencia { get; set; }
    public int? UsuarioId { get; set; }
    public string? NombreEmpleado { get; set; }
    public int? NumeroMesa { get; set; }
    public int? NumeroPedidoLlevar { get; set; }
    public int? NumeroDelivery { get; set; }
    public string? EstadoPago { get; set; }
    public DateTime? FechaPago { get; set; }
    public bool? Anulada { get; set; }
    public string? MotivoAnulacion { get; set; }
    public DateTime? FechaAnulacion { get; set; }
    public string? DeliveryNombreReceptor { get; set; }
    public string? DeliveryTelefono { get; set; }
    public string? DeliveryDireccion { get; set; }
    public string? DeliveryReferencia { get; set; }
    public string? DeliveryRepartidor { get; set; }
    public double? DeliveryCostoEnvio { get; set; }
}

internal sealed class FacturaItemAnterior
{
    public int Id { get; set; }
    public int FacturaId { get; set; }
    public string? ProductoNombre { get; set; }
    public double? PrecioUnitario { get; set; }
    public int? Cantidad { get; set; }
    public string? Modificadores { get; set; }
    public string? Nota { get; set; }
}

internal sealed class ClienteAnterior
{
    public int Id { get; set; }
    public string? Nombre { get; set; }
    public string? Telefono { get; set; }
    public string? Direccion { get; set; }
    public string? Referencia { get; set; }
    public string? Notas { get; set; }
    public DateTime? FechaCreacion { get; set; }
    public DateTime? FechaUltimoPedido { get; set; }
    public int? TotalPedidos { get; set; }
}

internal sealed class MandadoAnterior
{
    public int Id { get; set; }
    public string? Nombre { get; set; }
    public double? Monto { get; set; }
    public string? Nota { get; set; }
    public bool? Pagado { get; set; }
    public DateTime? Fecha { get; set; }
    public DateTime? FechaPago { get; set; }
}

internal sealed class GastoAnterior
{
    public int Id { get; set; }
    public DateTime? Fecha { get; set; }
    public string? Concepto { get; set; }
    public double? Monto { get; set; }
    public int? UsuarioId { get; set; }
    public string? NombreUsuario { get; set; }
}

internal sealed class ConfiguracionAnterior
{
    public int Id { get; set; }
    public string? Ruc { get; set; }
    public string? ImpresoraCaja { get; set; }
    public string? ImpresoraCocina { get; set; }
    public string? ImpresoraGaveta { get; set; }
    public bool? ImprimirAutomatico { get; set; }
    public bool? ImprimirComandaCocina { get; set; }
    public string? CarpetaRespaldoDrive { get; set; }
}

internal sealed class BaseAnteriorContext : DbContext
{
    public BaseAnteriorContext(DbContextOptions<BaseAnteriorContext> opciones) : base(opciones) { }

    public DbSet<CategoriaAnterior> Categorias => Set<CategoriaAnterior>();
    public DbSet<ProductoAnterior> Productos => Set<ProductoAnterior>();
    public DbSet<MesaAnterior> Mesas => Set<MesaAnterior>();
    public DbSet<FacturaAnterior> Facturas => Set<FacturaAnterior>();
    public DbSet<FacturaItemAnterior> FacturaItems => Set<FacturaItemAnterior>();
    public DbSet<ClienteAnterior> Clientes => Set<ClienteAnterior>();
    public DbSet<MandadoAnterior> Mandados => Set<MandadoAnterior>();
    public DbSet<GastoAnterior> Gastos => Set<GastoAnterior>();
    public DbSet<ConfiguracionAnterior> Configuracion => Set<ConfiguracionAnterior>();

    protected override void OnModelCreating(ModelBuilder m)
    {
        m.Entity<CategoriaAnterior>(b =>
        {
            b.ToTable("categorias");
            b.Property(x => x.Id).HasColumnName("id");
            b.Property(x => x.Nombre).HasColumnName("nombre");
            b.Property(x => x.Orden).HasColumnName("orden");
        });
        m.Entity<ProductoAnterior>(b =>
        {
            b.ToTable("productos");
            b.Property(x => x.Id).HasColumnName("id");
            b.Property(x => x.Nombre).HasColumnName("nombre");
            b.Property(x => x.Precio).HasColumnName("precio");
            b.Property(x => x.Categoria).HasColumnName("categoria");
            b.Property(x => x.Disponible).HasColumnName("disponible");
            b.Property(x => x.ModificadoresDisponibles).HasColumnName("modificadores_disponibles");
            b.Property(x => x.NotaCocina).HasColumnName("nota_cocina");
            b.Property(x => x.FotoRuta).HasColumnName("foto_ruta");
            b.Property(x => x.EsOferta).HasColumnName("es_oferta");
            b.Property(x => x.DescripcionOferta).HasColumnName("descripcion_oferta");
        });
        m.Entity<MesaAnterior>(b =>
        {
            b.ToTable("mesas");
            b.Property(x => x.Id).HasColumnName("id");
            b.Property(x => x.Tipo).HasColumnName("tipo");
        });
        Tabla<FacturaAnterior>(m, "facturas");
        Tabla<FacturaItemAnterior>(m, "factura_items");
        Tabla<ClienteAnterior>(m, "clientes_delivery");
        Tabla<MandadoAnterior>(m, "mandados");
        Tabla<GastoAnterior>(m, "gastos_caja");
        Tabla<ConfiguracionAnterior>(m, "configuracion_negocio");
    }

    /// <summary>Las columnas de Python usan guion bajo: FechaPago ↔ fecha_pago.</summary>
    private static void Tabla<T>(ModelBuilder m, string tabla) where T : class
    {
        m.Entity<T>(b =>
        {
            b.ToTable(tabla);
            foreach (var p in typeof(T).GetProperties())
                b.Property(p.Name).HasColumnName(ConGuion(p.Name));
        });
    }

    internal static string ConGuion(string nombre) =>
        string.Concat(nombre.Select((c, i) => i > 0 && char.IsUpper(c) ? "_" + char.ToLowerInvariant(c) : char.ToLowerInvariant(c).ToString()));
}
