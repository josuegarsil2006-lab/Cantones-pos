#nullable enable
using System.Text.Json;
using Cantones.Domain.Entidades;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Cantones.Infrastructure.Persistencia;

/// <summary>
/// Lee (solo lectura) la base del sistema en Python y trae categorías, productos, fotos y mesas.
/// No toca la base vieja: se abre con mode=ReadOnly.
/// </summary>
internal sealed class ImportadorSistemaAnterior
{
    private readonly string _rutaBase;
    private readonly string _carpetaFotosVieja;
    private readonly string _carpetaFotosNueva;

    public ImportadorSistemaAnterior(string rutaBase, string carpetaFotosVieja, string carpetaFotosNueva)
    {
        _rutaBase = rutaBase;
        _carpetaFotosVieja = carpetaFotosVieja;
        _carpetaFotosNueva = carpetaFotosNueva;
    }

    public bool Disponible => File.Exists(_rutaBase);

    /// <summary>Lee con LINQ (EF Core) sobre la base vieja abierta en solo lectura: sin SQL escrito a mano.</summary>
    public (List<Categoria> Categorias, List<Producto> Productos, int Mesas) Leer()
    {
        var cadena = new SqliteConnectionStringBuilder { DataSource = _rutaBase, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString();
        using var vieja = new BaseAnteriorContext(new DbContextOptionsBuilder<BaseAnteriorContext>().UseSqlite(cadena).Options);
        var orden = 1;
        var categorias = vieja.Categorias.AsNoTracking().OrderBy(c => c.Orden).ThenBy(c => c.Id).ToList()
            .Select(c => new Categoria(c.Nombre, orden++)).ToList();
        var productos = vieja.Productos.AsNoTracking().OrderBy(p => p.Id).ToList().Where(p => p.Precio > 0).Select(Convertir).ToList();
        var mesas = vieja.Mesas.AsNoTracking().Count(m => m.Tipo == "local");
        return (categorias, productos, mesas);
    }

    /// <summary>Impresoras, RUC y carpeta de Drive que ya estaban configurados (para no moverlos).</summary>
    public Application.DatosNegocio? LeerConfiguracion()
    {
        try
        {
            using var vieja = ImportadorHistorial.AbrirSoloLectura(_rutaBase);
            var c = vieja.Configuracion.AsNoTracking().OrderBy(x => x.Id).FirstOrDefault();
            if (c is null) return null;
            return new Application.DatosNegocio
            {
                Ruc = c.Ruc?.Trim() ?? "", ImpresoraCaja = c.ImpresoraCaja?.Trim() ?? "", ImpresoraCocina = c.ImpresoraCocina?.Trim() ?? "",
                ImpresoraGaveta = c.ImpresoraGaveta?.Trim() ?? "", ImprimirAlCobrar = c.ImprimirAutomatico ?? true,
                ImprimirComanda = c.ImprimirComandaCocina ?? true, CarpetaNube = c.CarpetaRespaldoDrive?.Trim() ?? "",
            };
        }
        catch (SqliteException)
        {
            return null;
        }
    }

    private Producto Convertir(ProductoAnterior v)
    {
        var p = new Producto(v.Nombre, Convert.ToDecimal(v.Precio), v.Categoria ?? "");
        p.DefinirExtras(LeerModificadores(v.ModificadoresDisponibles), v.NotaCocina, CopiarFoto(v.FotoRuta));
        p.CambiarDisponibilidad(v.Disponible == 1);
        p.DefinirOferta(v.EsOferta == true, v.DescripcionOferta);
        return p;
    }

    private static IEnumerable<string> LeerModificadores(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto)) return Array.Empty<string>();
        try { return JsonSerializer.Deserialize<List<string>>(texto) ?? new List<string>(); }
        catch (JsonException) { return texto.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries); }
    }

    /// <summary>Copia la foto del plato a la carpeta nueva. Devuelve la ruta web o null si no existe.</summary>
    private string? CopiarFoto(string? rutaVieja)
    {
        if (string.IsNullOrWhiteSpace(rutaVieja)) return null;
        var nombre = Path.GetFileName(rutaVieja.Split('?')[0]);
        var origen = Path.Combine(_carpetaFotosVieja, nombre);
        if (!File.Exists(origen)) return null;
        Directory.CreateDirectory(_carpetaFotosNueva);
        File.Copy(origen, Path.Combine(_carpetaFotosNueva, nombre), overwrite: true);
        return $"/fotos_productos/{nombre}";
    }
}
