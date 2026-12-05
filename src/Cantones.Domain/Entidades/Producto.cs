#nullable enable
namespace Cantones.Domain.Entidades;

public sealed class Producto
{
    private Producto() { }

    public Producto(string nombre, decimal precio, string categoria)
    {
        CambiarDatos(nombre, precio, categoria);
        Disponible = true;
    }

    public int Id { get; private set; }
    public string Nombre { get; private set; } = string.Empty;
    public decimal Precio { get; private set; }
    public string Categoria { get; private set; } = string.Empty;
    public bool Disponible { get; private set; }
    public string? FotoRuta { get; private set; }
    public string Modificadores { get; private set; } = string.Empty;
    public string? NotaCocina { get; private set; }
    /// <summary>Plato en oferta: sale primero y con su texto (como en el sistema anterior).</summary>
    public bool EsOferta { get; private set; }
    public string? DescripcionOferta { get; private set; }

    internal void FijarId(int id) => Id = id;

    public IReadOnlyList<string> ListaModificadores =>
        Modificadores.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public void CambiarDatos(string nombre, decimal precio, string categoria)
    {
        if (string.IsNullOrWhiteSpace(nombre)) throw new ErrorDeNegocio("El producto necesita nombre.");
        if (nombre.Trim().Length > 150) throw new ErrorDeNegocio("El nombre es muy largo (máximo 150 letras).");
        if (precio > 100000) throw new ErrorDeNegocio("Revisá el precio: es demasiado alto.");
        if (precio <= 0) throw new ErrorDeNegocio("El precio debe ser mayor a cero.");
        Nombre = nombre.Trim();
        Precio = Dinero.Redondear(precio);
        Categoria = (categoria ?? string.Empty).Trim();
    }

    public void DefinirExtras(IEnumerable<string> modificadores, string? notaCocina, string? fotoRuta)
    {
        Modificadores = string.Join(", ", modificadores.Where(m => !string.IsNullOrWhiteSpace(m)).Select(m => m.Trim()));
        NotaCocina = string.IsNullOrWhiteSpace(notaCocina) ? null : notaCocina.Trim();
        FotoRuta = string.IsNullOrWhiteSpace(fotoRuta) ? null : fotoRuta.Trim();
    }

    public void CambiarDisponibilidad(bool disponible) => Disponible = disponible;

    public void DefinirOferta(bool esOferta, string? descripcion)
    {
        EsOferta = esOferta;
        DescripcionOferta = esOferta && !string.IsNullOrWhiteSpace(descripcion) ? descripcion.Trim()[..Math.Min(150, descripcion.Trim().Length)] : null;
    }

    public void CambiarFoto(string? fotoRuta) => FotoRuta = string.IsNullOrWhiteSpace(fotoRuta) ? null : fotoRuta.Trim();
}
