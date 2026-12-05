#nullable enable
namespace Cantones.Domain.Entidades;

/// <summary>Descuento de la cuenta y cambios que necesitan autorización (platos ya enviados a cocina).</summary>
public sealed partial class Pedido
{
    public TipoDescuento? TipoDescuento { get; private set; }
    public decimal ValorDescuento { get; private set; }
    public string? MotivoDescuento { get; private set; }
    public string? DescuentoAutorizadoPor { get; private set; }
    public string? MotivoCancelacion { get; private set; }

    public decimal MontoDescuento => TipoDescuento switch
    {
        Domain.TipoDescuento.Porcentaje => Dinero.Redondear(Subtotal * ValorDescuento / 100m),
        Domain.TipoDescuento.Monto => Math.Min(Subtotal, ValorDescuento),
        _ => 0m,
    };

    public decimal PorcentajeDescuento => Subtotal == 0 ? 0 : Math.Round(MontoDescuento * 100m / Subtotal, 2);

    public bool TienePlatosEnCocina => _items.Any(i => i.CantidadEnviada > 0);

    public void AplicarDescuento(TipoDescuento tipo, decimal valor, string motivo, string autorizadoPor)
    {
        AsegurarAbierto();
        if (valor <= 0) throw new ErrorDeNegocio("El descuento debe ser mayor a cero.");
        if (tipo == Domain.TipoDescuento.Porcentaje && valor > 100) throw new ErrorDeNegocio("El descuento no puede pasar de 100 %.");
        if (tipo == Domain.TipoDescuento.Monto && valor > Subtotal) throw new ErrorDeNegocio("El descuento no puede ser mayor que la cuenta.");
        if (string.IsNullOrWhiteSpace(motivo) || motivo.Trim().Length < 4) throw new ErrorDeNegocio("Escribí el motivo del descuento.");
        TipoDescuento = tipo;
        ValorDescuento = Dinero.Redondear(valor);
        MotivoDescuento = motivo.Trim();
        DescuentoAutorizadoPor = autorizadoPor;
    }

    public void QuitarDescuento()
    {
        AsegurarAbierto();
        TipoDescuento = null;
        ValorDescuento = 0;
        MotivoDescuento = null;
        DescuentoAutorizadoPor = null;
    }

    /// <summary>Baja la cantidad de un plato aunque ya esté en cocina (solo con autorización).</summary>
    public void ForzarCantidad(int itemId, int cantidad)
    {
        AsegurarAbierto();
        var item = BuscarItem(itemId);
        if (cantidad <= 0) { _items.Remove(item); return; }
        item.Forzar(cantidad);
    }

    /// <summary>Cancela la cuenta aunque tenga platos en cocina (solo con autorización y motivo).</summary>
    public void Anular(string motivo)
    {
        AsegurarAbierto();
        if (string.IsNullOrWhiteSpace(motivo) || motivo.Trim().Length < 5) throw new ErrorDeNegocio("Escribí el motivo de la cancelación.");
        MotivoCancelacion = motivo.Trim();
        Estado = EstadoPedido.Cancelado;
    }
}

public sealed partial class PedidoItem
{
    internal void Forzar(int cantidad)
    {
        if (cantidad > 99) throw new ErrorDeNegocio("No se pueden pedir más de 99 unidades en una línea.");
        Cantidad = cantidad;
        CantidadEnviada = Math.Min(CantidadEnviada, cantidad);
    }
}
