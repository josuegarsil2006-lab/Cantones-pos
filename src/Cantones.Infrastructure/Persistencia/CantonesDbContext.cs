#nullable enable
using Cantones.Domain.Entidades;
using Microsoft.EntityFrameworkCore;

namespace Cantones.Infrastructure.Persistencia;

/// <summary>Base de datos SQLite (Code-First). Todas las consultas pasan por LINQ parametrizado.</summary>
public sealed class CantonesDbContext : DbContext
{
    public CantonesDbContext(DbContextOptions<CantonesDbContext> opciones) : base(opciones) { }

    public DbSet<Producto> Productos => Set<Producto>();
    public DbSet<Categoria> Categorias => Set<Categoria>();
    public DbSet<Mesa> Mesas => Set<Mesa>();
    public DbSet<Pedido> Pedidos => Set<Pedido>();
    public DbSet<Factura> Facturas => Set<Factura>();
    public DbSet<Usuario> Usuarios => Set<Usuario>();

    protected override void OnModelCreating(ModelBuilder m)
    {
        ConfigurarCatalogo(m);
        ConfigurarPedidos(m);
        ConfigurarFacturas(m);
        ConfigurarSeguridad(m);
        ConfigurarCaja(m);
    }

    private static void ConfigurarCatalogo(ModelBuilder m)
    {
        m.Entity<Producto>(b =>
        {
            b.Property(p => p.Nombre).HasMaxLength(150);
            b.Property(p => p.Categoria).HasMaxLength(100);
            b.Property(p => p.Modificadores).HasMaxLength(500);
            b.HasIndex(p => p.Categoria);
        });
        m.Entity<Categoria>().HasIndex(c => c.Nombre).IsUnique();
        m.Entity<Mesa>().HasIndex(x => x.Numero).IsUnique();
    }

    private static void ConfigurarPedidos(ModelBuilder m)
    {
        m.Entity<Pedido>(b =>
        {
            b.OwnsOne(p => p.Entrega);
            b.HasMany(p => p.Items).WithOne().HasForeignKey(i => i.PedidoId).OnDelete(DeleteBehavior.Cascade);
            b.Navigation(p => p.Items).UsePropertyAccessMode(PropertyAccessMode.Field).AutoInclude();
            b.HasIndex(p => new { p.Estado, p.Tipo });
            b.HasIndex(p => p.AbiertoEn);
        });
        m.Entity<PedidoItem>().Property(i => i.Nombre).HasMaxLength(150);
    }

    private static void ConfigurarFacturas(ModelBuilder m)
    {
        m.Entity<Factura>(b =>
        {
            b.OwnsOne(f => f.Entrega);
            b.HasMany(f => f.Items).WithOne().HasForeignKey(i => i.FacturaId).OnDelete(DeleteBehavior.Cascade);
            b.Navigation(f => f.Items).UsePropertyAccessMode(PropertyAccessMode.Field).AutoInclude();
            b.HasMany(f => f.Pagos).WithOne().HasForeignKey(p => p.FacturaId).OnDelete(DeleteBehavior.Cascade);
            b.Navigation(f => f.Pagos).UsePropertyAccessMode(PropertyAccessMode.Field).AutoInclude();
            b.HasIndex(f => f.Fecha);
            b.HasIndex(f => new { f.EstadoPago, f.Anulada });
            b.HasIndex(f => f.FechaPago);
            b.HasIndex(f => f.ClaveIdempotencia).IsUnique();
        });
    }

    private static void ConfigurarSeguridad(ModelBuilder m)
    {
        m.Entity<Usuario>(b =>
        {
            b.HasIndex(u => u.NombreUsuario).IsUnique();
            b.Property(u => u.NombreUsuario).HasMaxLength(50);
            b.Property(u => u.NombreCompleto).HasMaxLength(100);
        });
        m.Entity<SesionUsuario>(b =>
        {
            b.HasIndex(s => s.Token).IsUnique();
            b.HasIndex(s => new { s.UsuarioId, s.CerradaEn });
        });
        m.Entity<RegistroAuditoria>(b =>
        {
            b.HasIndex(r => r.Fecha);
            b.HasIndex(r => new { r.Modulo, r.Accion });
        });
        m.Entity<SeccionAjustes>().HasIndex(s => s.Clave).IsUnique();
        m.Entity<Consecutivo>(b =>
        {
            b.HasIndex(c => c.Clave).IsUnique();
            b.Property(c => c.Version).IsConcurrencyToken();
        });
    }

    private static void ConfigurarCaja(ModelBuilder m)
    {
        m.Entity<Gasto>().HasIndex(g => g.Fecha);
        m.Entity<CierreCaja>().HasIndex(c => c.Hasta);
        m.Entity<EventoCocina>().HasIndex(e => e.Fecha);
        m.Entity<Cliente>(b =>
        {
            b.HasIndex(c => c.Telefono);
            b.HasIndex(c => c.Nombre);
        });
        m.Entity<Mandado>(b =>
        {
            b.HasMany(x => x.Movimientos).WithOne().HasForeignKey(x => x.MandadoId).OnDelete(DeleteBehavior.Cascade);
            b.Navigation(x => x.Movimientos).UsePropertyAccessMode(PropertyAccessMode.Field).AutoInclude();
        });
    }
}
