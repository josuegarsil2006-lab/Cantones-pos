#nullable enable
using Cantones.Application.Ajustes;
using Cantones.Infrastructure.Sistema;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Cantones.Infrastructure.Persistencia;

/// <summary>
/// Respaldo en caliente con la API de copia de SQLite (no hay que apagar el sistema).
/// La verificación abre la copia con EF Core y compara cuántas facturas, pedidos y usuarios tiene.
/// </summary>
public sealed class RespaldosSqlite : RespaldosBase
{
    private readonly OpcionesInfraestructura _op;

    public RespaldosSqlite(OpcionesInfraestructura op, AlmacenAjustes ajustes) : base(op, ajustes) => _op = op;

    public override bool SoportaRestaurar => true;
    protected override string Extension => ".db";

    protected override Task CopiarBaseAsync(string destino, CancellationToken ct)
    {
        using var origen = new SqliteConnection(_op.CadenaSqlite);
        using var copia = new SqliteConnection($"Data Source={destino};Pooling=False");
        origen.Open();
        copia.Open();
        origen.BackupDatabase(copia);
        return Task.CompletedTask;
    }

    protected override async Task<bool> VerificarContenidoAsync(string archivo, CancellationToken ct)
    {
        try
        {
            await using var copia = Contexto($"Data Source={archivo};Mode=ReadOnly;Pooling=False");
            await copia.Usuarios.CountAsync(ct);
            await copia.Facturas.CountAsync(ct);
            await copia.Pedidos.CountAsync(ct);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>Antes de restaurar hace un respaldo de lo actual; luego copia el respaldo encima de la base viva.</summary>
    public override async Task RestaurarAsync(string archivo, CancellationToken ct)
    {
        var ruta = Ruta(archivo);
        if (!await VerificarAsync(archivo, ct)) throw new Domain.ErrorDeNegocio("El respaldo no pasó la verificación de integridad.");
        await CrearAsync("antes-de-restaurar", ct);
        using (var origen = new SqliteConnection($"Data Source={ruta};Mode=ReadOnly;Pooling=False"))
        using (var viva = new SqliteConnection(_op.CadenaSqlite))
        {
            origen.Open();
            viva.Open();
            origen.BackupDatabase(viva);
        }
        SqliteConnection.ClearAllPools();
    }

    private static CantonesDbContext Contexto(string cadena) =>
        new(new DbContextOptionsBuilder<CantonesDbContext>().UseSqlite(cadena).Options);
}
