#nullable enable
namespace Cantones.Domain.Entidades;

/// <summary>Una factura del sistema anterior, tal como estaba guardada (se trae con su mismo número).</summary>
public sealed record FacturaHistorica(int Id, DateTime Fecha, string? Cliente, TipoOrden Tipo, int? Mesa, int Numero, int UsuarioId,
    string Empleado, decimal Subtotal, decimal Descuento, decimal CostoEnvio, decimal Total, MetodoPago Metodo, decimal Recibido,
    decimal Cambio, decimal? Dolares, decimal? TipoCambio, string? Banco, string? Referencia, bool Pendiente, DateTime? FechaPago,
    bool Anulada, string? MotivoAnulacion, DateTime? FechaAnulacion, DatosEntrega? Entrega,
    IReadOnlyList<(string Nombre, decimal Precio, int Cantidad, string Modificadores, string? Nota)> Items);

public sealed partial class Factura
{
    /// <summary>
    /// Trae una factura vieja sin cambiar su número ni sus montos. En el sistema anterior el total no incluía
    /// el envío; aquí sí (Total = comida + envío), así las estadísticas viejas y nuevas se suman igual.
    /// </summary>
    public static Factura Importar(FacturaHistorica h)
    {
        var f = new Factura
        {
            Id = h.Id, Fecha = h.Fecha, PedidoId = 0, Tipo = h.Tipo, NumeroMesa = h.Mesa, NumeroOrden = h.Numero,
            NombreCliente = string.IsNullOrWhiteSpace(h.Cliente) ? null : h.Cliente.Trim(), UsuarioId = h.UsuarioId,
            NombreEmpleado = h.Empleado, CobradoPor = h.Empleado, Subtotal = h.Subtotal, Descuento = h.Descuento,
            CostoEnvio = h.CostoEnvio, Total = Dinero.Redondear(h.Total + h.CostoEnvio), Entrega = h.Entrega,
            EstadoPago = h.Pendiente ? EstadoPago.Pendiente : EstadoPago.Pagada, FechaPago = h.Pendiente ? null : h.FechaPago ?? h.Fecha,
        };
        f.Titulo = h.Tipo switch { TipoOrden.Mesa => $"Mesa {h.Mesa}", TipoOrden.Delivery => $"Delivery #{h.Numero}", _ => $"Para llevar #{h.Numero}" };
        foreach (var i in h.Items) f._items.Add(new FacturaItem(i.Nombre, Dinero.Redondear(i.Precio), Math.Max(1, i.Cantidad), i.Modificadores, i.Nota));
        if (!h.Pendiente)
            f.AplicarPagos(new[] { new ResultadoPago(h.Metodo, Dinero.Redondear(f.Total + h.Cambio), h.Cambio, h.Dolares, h.TipoCambio, h.Banco, h.Referencia) });
        else f.Metodo = MetodoPago.EfectivoCordobas;
        if (h.Anulada) f.MarcarAnuladaHistorica(h.MotivoAnulacion, h.FechaAnulacion ?? h.Fecha);
        return f;
    }

    private void MarcarAnuladaHistorica(string? motivo, DateTime fecha)
    {
        Anulada = true;
        MotivoAnulacion = string.IsNullOrWhiteSpace(motivo) ? "Anulada en el sistema anterior" : motivo.Trim();
        AnuladaPor = "Sistema anterior";
        AnulacionAutorizadaPor = "Sistema anterior";
        FechaAnulacion = fecha;
    }
}
