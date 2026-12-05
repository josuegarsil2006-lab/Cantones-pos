#nullable enable
using Cantones.Application.Ajustes;
using Cantones.Application.Semilla;
using Cantones.Domain.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Cantones.Infrastructure.Persistencia;

/// <summary>Crea la base la primera vez y la llena con el menú del sistema anterior (o el menú inicial).</summary>
internal static class InicializadorBase
{
    public static async Task PrepararAsync(CantonesDbContext db, OpcionesInfraestructura op, AlmacenAjustes ajustes, ILogger logger, CancellationToken ct)
    {
        var anterior = new ImportadorSistemaAnterior(op.BaseSistemaAnterior, op.CarpetaFotosSistemaAnterior, op.CarpetaFotosNueva);
        if (anterior.Disponible && anterior.LeerConfiguracion() is { } config)
        {
            ajustes.UsarConfiguracionAnterior(config);
            logger.LogInformation("Se usan las impresoras del sistema anterior: caja «{Caja}», cocina «{Cocina}».", config.ImpresoraCaja, config.ImpresoraCocina);
        }
        await db.Database.EnsureCreatedAsync(ct);
        if (!await EsquemaActualAsync(db, ct))
        {
            var archivo = db.Database.GetDbConnection().DataSource;
            await db.Database.CloseConnectionAsync();
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            var guardado = archivo + $".esquema-viejo-{DateTime.Now:yyyyMMddHHmm}";
            File.Move(archivo, guardado);
            logger.LogWarning("La base tenía el esquema de una versión anterior. Se guardó como {Archivo} y se creó una nueva.", guardado);
            await db.Database.EnsureCreatedAsync(ct);
        }
        if (await db.Productos.AnyAsync(ct)) return;
        var importador = new ImportadorSistemaAnterior(op.BaseSistemaAnterior, op.CarpetaFotosSistemaAnterior, op.CarpetaFotosNueva);
        if (importador.Disponible)
        {
            var (categorias, productos, mesas) = importador.Leer();
            Cargar(db, categorias, productos, Enumerable.Range(1, Math.Max(1, mesas)).Select(n => new Mesa(n, 4)));
            logger.LogInformation("Menú importado del sistema anterior: {Productos} productos.", productos.Count);
        }
        else
        {
            var menu = MenuInicial.Leer(op.ArchivoMenuInicial);
            Cargar(db, menu.CrearCategorias(), menu.CrearProductos(), menu.CrearMesas());
            logger.LogInformation("No se encontró el sistema anterior; se cargó el menú inicial.");
        }
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Si falta una tabla de la versión actual, la base es de una versión anterior.</summary>
    private static async Task<bool> EsquemaActualAsync(CantonesDbContext db, CancellationToken ct)
    {
        try
        {
            await db.Set<SeccionAjustes>().AnyAsync(ct);
            await db.Set<Mandado>().AnyAsync(ct);
            await db.Set<Cliente>().AnyAsync(ct);
            await db.Set<EventoCocina>().AnyAsync(ct);
            await db.Set<Producto>().Select(p => p.EsOferta).FirstOrDefaultAsync(ct);
            await db.Set<Factura>().Select(f => f.EstadoPago).FirstOrDefaultAsync(ct);
            return true;
        }
        catch (Microsoft.Data.Sqlite.SqliteException)
        {
            return false;
        }
    }

    private static void Cargar(CantonesDbContext db, IEnumerable<Categoria> c, IEnumerable<Producto> p, IEnumerable<Mesa> m)
    {
        db.Categorias.AddRange(c);
        db.Productos.AddRange(p);
        db.Mesas.AddRange(m);
    }
}
