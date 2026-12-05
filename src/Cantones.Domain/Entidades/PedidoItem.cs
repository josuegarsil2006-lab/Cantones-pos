#nullable enable
namespace Cantones.Domain.Entidades;

public sealed partial class PedidoItem
{
    private PedidoItem() { }

    internal PedidoItem(int? productoId, string nombre, decimal precioUnitario, int cantidad, string modificadores, string? nota)
    {
        ProductoId = productoId;
        Nombre = nombre;
        PrecioUnitario = Dinero.Redondear(precioUnitario);
        Modificadores = modificadores;
        Nota = nota;
        CambiarCantidad(cantidad);
    }

    public int Id { get; private set; }
    public int PedidoId { get; private set; }
    public int? ProductoId { get; private set; }
    public string Nombre { get; private set; } = string.Empty;
    public decimal PrecioUnitario { get; private set; }
    public int Cantidad { get; private set; }
    public string Modificadores { get; private set; } = string.Empty;
    public string? Nota { get; private set; }
    /// <summary>Cuántas unidades de esta línea ya salieron en una comanda.</summary>
    public int CantidadEnviada { get; private set; }

    public decimal Subtotal => Dinero.Redondear(PrecioUnitario * Cantidad);
    public int CantidadPorEnviar => Math.Max(0, Cantidad - CantidadEnviada);

    internal void FijarId(int id, int pedidoId)
    {
        Id = id;
        PedidoId = pedidoId;
    }

    internal void CambiarCantidad(int cantidad)
    {
        if (cantidad <= 0) throw new ErrorDeNegocio("La cantidad debe ser mayor a cero.");
        if (cantidad > 99) throw new ErrorDeNegocio("No se pueden pedir más de 99 unidades en una línea.");
        if (cantidad < CantidadEnviada) throw new ErrorDeNegocio("Ese plato ya salió a cocina. Pedí al gerente que lo anule.");
        Cantidad = cantidad;
    }

    internal void CambiarNota(string modificadores, string? nota)
    {
        if (CantidadEnviada > 0) throw new ErrorDeNegocio("La nota ya salió a cocina y no se puede cambiar.");
        Modificadores = modificadores;
        Nota = nota;
    }

    internal bool Coincide(int? productoId, string modificadores, string? nota) =>
        ProductoId == productoId && Modificadores == modificadores && Nota == nota && CantidadEnviada == 0;

    internal void MarcarEnviado() => CantidadEnviada = Cantidad;
}
