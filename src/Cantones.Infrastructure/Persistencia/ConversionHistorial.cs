#nullable enable
using Cantones.Domain;
using Cantones.Domain.Entidades;

namespace Cantones.Infrastructure.Persistencia;

/// <summary>Convierte las filas del sistema en Python a las entidades nuevas (sin perder ningún dato de dinero).</summary>
internal static class ConversionHistorial
{
    private const string Sistema = "Sistema anterior";

    public static FacturaHistorica Factura(FacturaAnterior f, List<FacturaItemAnterior> items)
    {
        var tipo = Tipo(f);
        var numero = tipo switch { TipoOrden.ParaLlevar => f.NumeroPedidoLlevar ?? 0, TipoOrden.Delivery => f.NumeroDelivery ?? 0, _ => 0 };
        var envio = tipo == TipoOrden.Delivery ? D(f.DeliveryCostoEnvio) : 0m;
        var cliente = string.IsNullOrWhiteSpace(f.NombreCliente) ? f.DeliveryNombreReceptor : f.NombreCliente;
        var entrega = tipo == TipoOrden.Delivery
            ? new DatosEntrega(f.DeliveryTelefono?.Trim() ?? "", f.DeliveryDireccion?.Trim() ?? "", Vacio(f.DeliveryReferencia), envio, Vacio(f.DeliveryRepartidor))
            : null;
        return new FacturaHistorica(f.Id, f.Fecha!.Value, cliente, tipo, tipo == TipoOrden.Mesa ? f.NumeroMesa : null, numero, f.UsuarioId ?? 0,
            f.NombreEmpleado?.Trim() ?? "", D(f.Subtotal), D(f.Descuento), envio, D(f.Total), Metodo(f.MetodoPago), D(f.MontoRecibido),
            D(f.Cambio), f.PagoMontoUsd is > 0 ? D(f.PagoMontoUsd) : null, f.PagoTipoCambio is > 0 ? D(f.PagoTipoCambio) : null,
            Vacio(f.BancoTransferencia), Vacio(f.ReferenciaTransferencia), string.Equals(f.EstadoPago, "pendiente", StringComparison.OrdinalIgnoreCase),
            f.FechaPago, f.Anulada == true, f.MotivoAnulacion, f.FechaAnulacion, entrega,
            items.Select(i => (i.ProductoNombre?.Trim() ?? "Producto", D(i.PrecioUnitario), i.Cantidad ?? 1, i.Modificadores?.Trim() ?? "", Vacio(i.Nota))).ToList());
    }

    /// <summary>"local" con mesa = Mesa; "local" sin mesa = venta en el local; los demás igual que antes.</summary>
    private static TipoOrden Tipo(FacturaAnterior f) => (f.TipoOrden ?? "").Trim().ToLowerInvariant() switch
    {
        "delivery" => TipoOrden.Delivery,
        "para_llevar" => TipoOrden.ParaLlevar,
        _ => f.NumeroMesa is > 0 ? TipoOrden.Mesa : TipoOrden.VentaRapida,
    };

    private static MetodoPago Metodo(string? m) => (m ?? "").Trim() switch
    {
        "Efectivo Dólares" or "Efectivo Dolares" => MetodoPago.EfectivoDolares,
        "Transferencia" => MetodoPago.Transferencia,
        "Tarjeta" => MetodoPago.Tarjeta,
        _ => MetodoPago.EfectivoCordobas,
    };

    public static Cliente Cliente(ClienteAnterior c) => Domain.Entidades.Cliente.Importar(c.Nombre!, c.Telefono, c.Direccion, c.Referencia,
        c.Notas, c.FechaCreacion ?? c.FechaUltimoPedido ?? DateTime.Now, c.FechaUltimoPedido, c.TotalPedidos ?? 0);

    public static Mandado Mandado(MandadoAnterior m)
    {
        var fecha = m.Fecha ?? DateTime.Now;
        var nuevo = Domain.Entidades.Mandado.Crear(m.Nombre!, D(m.Monto), m.Nota, Sistema, fecha);
        if (m.Pagado == true) nuevo.PagarTodo(Sistema, m.FechaPago ?? fecha);
        return nuevo;
    }

    public static Gasto Gasto(GastoAnterior g) =>
        new(g.Concepto!, D(g.Monto), g.UsuarioId ?? 0, g.NombreUsuario?.Trim() is { Length: > 0 } u ? u : Sistema, g.Fecha!.Value);

    private static decimal D(double? v) => v is null ? 0m : Dinero.Redondear((decimal)v.Value);

    private static string? Vacio(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
