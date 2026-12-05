#nullable enable
using System.Globalization;
using System.Text.RegularExpressions;
using Cantones.Domain.Entidades;

namespace Cantones.Domain.Servicios;

public sealed record OpcionTamano(int ProductoId, string Etiqueta, decimal Precio);

public sealed record GrupoProducto(string Nombre, string Categoria, string? FotoRuta,
    IReadOnlyList<string> Modificadores, IReadOnlyList<OpcionTamano> Opciones)
{
    public decimal PrecioDesde => Opciones.Min(o => o.Precio);
    public bool TieneTamanos => Opciones.Count > 1;
}

/// <summary>
/// Junta los productos que son el mismo plato en distintos tamaños
/// ("Arroz Cantones de 120", "Arroz Cantones de 150"...) en un solo grupo con botones.
/// </summary>
public static partial class AgrupadorDeTamanos
{
    [GeneratedRegex(@"^(?<base>.+?)\s*\((?<tam>\d+\s*(?:pzs|pers|unids)\.?)\)$", RegexOptions.IgnoreCase)]
    private static partial Regex Parentesis();

    [GeneratedRegex(@"^(?<pre>.*?)(?<tam>\d+\s*pzs)\s+(?<post>.+)$", RegexOptions.IgnoreCase)]
    private static partial Regex Piezas();

    [GeneratedRegex(@"^(?<base>.+?)\s+(?:de\s+)?(?<tam>(?:Entero\s+)?\d+)$", RegexOptions.IgnoreCase)]
    private static partial Regex NumeroFinal();

    public static (string Base, string? Tamano) Separar(string nombre)
    {
        var limpio = nombre.Trim();
        var m = Parentesis().Match(limpio);
        if (m.Success) return (m.Groups["base"].Value.Trim(), m.Groups["tam"].Value.Trim());
        m = Piezas().Match(limpio);
        if (m.Success) return ((m.Groups["pre"].Value + m.Groups["post"].Value).Trim(), m.Groups["tam"].Value.Trim());
        m = NumeroFinal().Match(limpio);
        return m.Success ? (m.Groups["base"].Value.Trim(), m.Groups["tam"].Value.Trim()) : (limpio, null);
    }

    public static IReadOnlyList<GrupoProducto> Agrupar(IEnumerable<Producto> productos)
    {
        var separados = productos.Select(p => (Producto: p, Partes: Separar(p.Nombre))).ToList();
        return separados
            .GroupBy(x => (x.Producto.Categoria, Base: x.Partes.Base.ToLowerInvariant()))
            .SelectMany(g => CrearGrupos(g.ToList()))
            .ToList();
    }

    private static IEnumerable<GrupoProducto> CrearGrupos(List<(Producto Producto, (string Base, string? Tamano) Partes)> lista)
    {
        if (lista.Count == 1)
        {
            var p = lista[0].Producto;
            yield return new GrupoProducto(p.Nombre, p.Categoria, p.FotoRuta, p.ListaModificadores,
                new[] { new OpcionTamano(p.Id, Etiqueta(p.Precio), p.Precio) });
            yield break;
        }
        var opciones = lista.OrderBy(x => x.Producto.Precio)
            .Select(x => new OpcionTamano(x.Producto.Id, x.Partes.Tamano ?? Etiqueta(x.Producto.Precio), x.Producto.Precio))
            .ToList();
        var primero = lista[0];
        var foto = lista.Select(x => x.Producto.FotoRuta).FirstOrDefault(f => f is not null);
        var mods = lista.SelectMany(x => x.Producto.ListaModificadores).Distinct().ToList();
        yield return new GrupoProducto(primero.Partes.Base, primero.Producto.Categoria, foto, mods, opciones);
    }

    private static string Etiqueta(decimal precio) => precio.ToString("0.##", CultureInfo.InvariantCulture);
}
