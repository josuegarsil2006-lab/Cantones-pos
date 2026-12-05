#nullable enable
using System.Text.Json;
using Cantones.Domain.Entidades;

namespace Cantones.Application.Semilla;

public sealed record ProductoInicial(string Nombre, decimal Precio, string Categoria, bool Disponible,
    List<string>? Modificadores, string? NotaCocina);

/// <summary>Menú que se carga la primera vez (exportado de la base del sistema anterior).</summary>
public sealed record MenuInicial(List<string> Categorias, List<ProductoInicial> Productos, int Mesas)
{
    private static readonly JsonSerializerOptions Opciones = new() { PropertyNameCaseInsensitive = true };

    public static MenuInicial Leer(string rutaArchivo)
    {
        if (!File.Exists(rutaArchivo)) return new MenuInicial(new(), new(), 12);
        var json = File.ReadAllText(rutaArchivo);
        return JsonSerializer.Deserialize<MenuInicial>(json, Opciones) ?? new MenuInicial(new(), new(), 12);
    }

    public IEnumerable<Categoria> CrearCategorias() => Categorias.Select((nombre, i) => new Categoria(nombre, i + 1));

    public IEnumerable<Producto> CrearProductos() => Productos.Where(p => p.Precio > 0).Select(p =>
    {
        var producto = new Producto(p.Nombre, p.Precio, p.Categoria);
        producto.DefinirExtras(p.Modificadores ?? new List<string>(), p.NotaCocina, null);
        producto.CambiarDisponibilidad(p.Disponible);
        return producto;
    });

    public IEnumerable<Mesa> CrearMesas() => Enumerable.Range(1, Math.Clamp(Mesas, 1, 60)).Select(n => new Mesa(n, n % 3 == 0 ? 6 : 4));
}
