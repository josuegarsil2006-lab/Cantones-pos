#nullable enable
namespace Cantones.Domain.Entidades;

public sealed class Mesa
{
    private Mesa() { }

    public Mesa(int numero, int sillas)
    {
        if (numero <= 0) throw new ErrorDeNegocio("El número de mesa debe ser mayor a cero.");
        Numero = numero;
        Sillas = sillas <= 0 ? 4 : sillas;
    }

    public int Id { get; private set; }
    public int Numero { get; private set; }
    public int Sillas { get; private set; }

    internal void FijarId(int id) => Id = id;
}
