#nullable enable
namespace Cantones.Domain.Entidades;

public sealed class Categoria
{
    private Categoria() { }

    public Categoria(string nombre, int orden)
    {
        if (string.IsNullOrWhiteSpace(nombre)) throw new ErrorDeNegocio("La categoría necesita nombre.");
        Nombre = nombre.Trim();
        Orden = orden;
    }

    public int Id { get; private set; }
    public string Nombre { get; private set; } = string.Empty;
    public int Orden { get; private set; }

    internal void FijarId(int id) => Id = id;

    public void Renombrar(string nombre)
    {
        if (string.IsNullOrWhiteSpace(nombre)) throw new ErrorDeNegocio("La categoría necesita nombre.");
        Nombre = nombre.Trim().Length > 100 ? nombre.Trim()[..100] : nombre.Trim();
    }

    public void CambiarOrden(int orden) => Orden = orden;
}
