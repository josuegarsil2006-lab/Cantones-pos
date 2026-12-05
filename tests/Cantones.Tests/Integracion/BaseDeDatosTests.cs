#nullable enable
using Cantones.Domain;
using Cantones.Domain.Entidades;
using Cantones.Infrastructure.Persistencia;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Cantones.Tests.Integracion;

/// <summary>
/// Pruebas con SQLite real (en memoria). Verifican que EF Core guarda y vuelve a leer todo bien:
/// pedidos con platos, facturas con pagos mixtos, fiados, mandados con movimientos, facturas del sistema anterior y la bitácora.
/// </summary>
public sealed class BaseDeDatosTests : IDisposable
{
    private static readonly DateTime Ahora = new(2026, 12, 3, 12, 0, 0);
    private readonly SqliteConnection _conexion = new("Data Source=:memory:");

    public BaseDeDatosTests()
    {
        _conexion.Open();
        using var db = Nueva();
        db.Database.EnsureCreated();
    }

    private CantonesDbContext Nueva() => new(new DbContextOptionsBuilder<CantonesDbContext>().UseSqlite(_conexion).Options);

    public void Dispose() => _conexion.Dispose();

    [Fact]
    public void Guarda_y_lee_pedido_y_factura_mixta()
    {
        int facturaId;
        using (var db = Nueva())
        {
            var producto = new Producto("Arroz Cantones", 150m, "Arroz");
            db.Productos.Add(producto);
            db.SaveChanges();
            var pedido = new Pedido(TipoOrden.ParaLlevar, 1, null, 1, "Karla", Ahora);
            pedido.AgregarProducto(producto, 2, "", "sin cebolla");
            pedido.AplicarDescuento(TipoDescuento.Porcentaje, 10, "cliente frecuente", "María");
            db.Pedidos.Add(pedido);
            db.SaveChanges();
            pedido.MarcarCobrado();
            var pagos = new[]
            {
                new ResultadoPago(MetodoPago.Transferencia, 70m, 0, null, null, "BAC", "12345"),
                new ResultadoPago(MetodoPago.EfectivoCordobas, 500m, 300m, null, null, null, null),
            };
            var factura = Factura.Crear(pedido, pagos, Ahora, 1, "Karla", "clave-unica-1");
            db.Facturas.Add(factura);
            db.SaveChanges();
            facturaId = factura.Id;
        }
        using (var db = Nueva())
        {
            var f = db.Facturas.Single(x => x.Id == facturaId);
            Assert.Equal(2, f.Pagos.Count);
            Assert.Single(f.Items);
            Assert.Equal(270m, f.Total);
            Assert.Single(db.Pedidos.ToList().Single().Items);
        }
    }

    [Fact]
    public void La_clave_de_cobro_no_se_puede_repetir()
    {
        using var db = Nueva();
        var p1 = Cobrado(db);
        var p2 = Cobrado(db);
        var pago = new ResultadoPago(MetodoPago.Tarjeta, 100m, 0, null, null, null, null);
        db.Facturas.Add(Factura.Crear(p1, new[] { pago }, Ahora, 1, "Karla", "misma-clave"));
        db.SaveChanges();
        db.Facturas.Add(Factura.Crear(p2, new[] { pago }, Ahora, 1, "Karla", "misma-clave"));
        Assert.ThrowsAny<DbUpdateException>(() => db.SaveChanges());
    }

    [Fact]
    public void Guarda_mandados_con_movimientos_y_facturas_viejas_con_su_numero()
    {
        using (var db = Nueva())
        {
            var m = Mandado.Crear("Juan el mandado", 300m, null, "María", Ahora);
            m.Abonar(100m, null, "María", Ahora);
            db.Set<Mandado>().Add(m);
            db.Facturas.Add(Factura.Importar(new FacturaHistorica(9876, Ahora, "Lucía", TipoOrden.ParaLlevar, null, 4, 1, "Josué",
                100m, 0m, 0m, 100m, MetodoPago.Transferencia, 100m, 0m, null, null, "BAC", "555", false, Ahora, false, null, null, null,
                new[] { ("Arroz", 100m, 1, "", (string?)null) })));
            db.SaveChanges();
        }
        using (var db = Nueva())
        {
            var m = db.Set<Mandado>().Single();
            Assert.Equal(200m, m.Saldo);
            Assert.Equal(2, m.Movimientos.Count);
            var f = db.Facturas.Single(x => x.Id == 9876);
            Assert.Single(f.Items);
            Assert.Equal("Transferencia", f.NombreMetodo);
        }
    }

    private static Pedido Cobrado(CantonesDbContext db)
    {
        var producto = new Producto("Gaseosa", 100m, "Bebidas");
        db.Productos.Add(producto);
        var p = new Pedido(TipoOrden.VentaRapida, 1, null, 1, "Karla", Ahora);
        p.AgregarProducto(producto, 1, "", null);
        db.Pedidos.Add(p);
        db.SaveChanges();
        p.MarcarCobrado();
        return p;
    }

    [Fact]
    public void Guarda_sesiones_ajustes_bitacora_y_consecutivos()
    {
        using (var db = Nueva())
        {
            db.Set<SesionUsuario>().Add(new SesionUsuario(1, "caja", "127.0.0.1", "prueba", Ahora));
            db.Set<SeccionAjustes>().Add(new SeccionAjustes("ventas", "{}", Ahora, "admin"));
            db.Set<RegistroAuditoria>().Add(RegistroAuditoria.Crear(Ahora, 1, "caja", "Ventas", "Cobrar", "x", null, "1", NivelAuditoria.Info, "INICIO"));
            var c = new Consecutivo("pedido:ParaLlevar:20261203");
            c.Siguiente();
            db.Set<Consecutivo>().Add(c);
            db.SaveChanges();
        }
        using (var db = Nueva())
        {
            Assert.Equal(1, db.Set<Consecutivo>().Single().Valor);
            var r = db.Set<RegistroAuditoria>().Single();
            Assert.Equal(r.Hash, r.CalcularHash());
            Assert.Single(db.Set<SesionUsuario>().Where(s => s.CerradaEn == null));
        }
    }
}
