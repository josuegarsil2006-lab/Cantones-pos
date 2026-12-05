#nullable enable
namespace Cantones.Domain;

/// <summary>Los tres paneles del sistema. El cajero vende, el gerente supervisa y el administrador controla todo.</summary>
public enum Rol { Cajero = 1, Gerente = 2, Administrador = 3 }

public enum TipoOrden { Mesa = 1, ParaLlevar = 2, Delivery = 3, VentaRapida = 4 }

public enum EstadoPedido { Abierto = 1, Cobrado = 2, Cancelado = 3 }

public enum EstadoCocina { SinEnviar = 0, EnCocina = 1, Listo = 2 }

public enum MetodoPago { EfectivoCordobas = 1, EfectivoDolares = 2, Transferencia = 3, Tarjeta = 4 }

/// <summary>Pendiente = fiado: la factura se entrega y se cobra después.</summary>
public enum EstadoPago { Pagada = 1, Pendiente = 2 }

public enum TipoDescuento { Porcentaje = 1, Monto = 2 }

/// <summary>Error de una regla del negocio. Su mensaje se puede mostrar al cajero tal cual.</summary>
public sealed class ErrorDeNegocio : Exception
{
    public ErrorDeNegocio(string mensaje) : base(mensaje) { }
}

/// <summary>Dinero siempre en decimal y redondeado a centavos.</summary>
public static class Dinero
{
    public static decimal Redondear(decimal monto) => Math.Round(monto, 2, MidpointRounding.AwayFromZero);
}
