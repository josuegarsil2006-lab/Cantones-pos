#nullable enable
using Cantones.Application.Interfaces;
using Cantones.Domain;
using Cantones.Domain.Entidades;

namespace Cantones.Application.Pagos;

public sealed class PagoEfectivoCordobas : IEstrategiaPago
{
    public MetodoPago Metodo => MetodoPago.EfectivoCordobas;

    public ResultadoPago Procesar(decimal total, SolicitudPago solicitud, DatosNegocio negocio)
    {
        var recibido = Dinero.Redondear(solicitud.MontoRecibido ?? 0m);
        if (recibido < total) throw new ErrorDeNegocio("El monto recibido no cubre el total.");
        return new ResultadoPago(Metodo, recibido, Dinero.Redondear(recibido - total), null, null, null, null);
    }
}

public sealed class PagoEfectivoDolares : IEstrategiaPago
{
    public MetodoPago Metodo => MetodoPago.EfectivoDolares;

    public ResultadoPago Procesar(decimal total, SolicitudPago solicitud, DatosNegocio negocio)
    {
        var dolares = Dinero.Redondear(solicitud.MontoDolares ?? 0m);
        if (dolares <= 0) throw new ErrorDeNegocio("Escribí cuántos dólares entregó el cliente.");
        var tasa = negocio.TipoCambioDolar;
        var equivalente = Dinero.Redondear(dolares * tasa);
        if (equivalente < total) throw new ErrorDeNegocio("Los dólares recibidos no cubren el total.");
        return new ResultadoPago(Metodo, equivalente, Dinero.Redondear(equivalente - total), dolares, tasa, null, null);
    }
}

public sealed class PagoTransferencia : IEstrategiaPago
{
    public MetodoPago Metodo => MetodoPago.Transferencia;

    public ResultadoPago Procesar(decimal total, SolicitudPago solicitud, DatosNegocio negocio)
    {
        var banco = (solicitud.Banco ?? string.Empty).Trim();
        var referencia = (solicitud.Referencia ?? string.Empty).Trim();
        if (!negocio.Bancos.Contains(banco)) throw new ErrorDeNegocio("Elegí el banco de la transferencia.");
        if (referencia.Length < 4 || referencia.Length > 40)
            throw new ErrorDeNegocio("Escribí el número de referencia de la transferencia.");
        return new ResultadoPago(Metodo, total, 0m, null, null, banco, referencia);
    }
}

public sealed class PagoTarjeta : IEstrategiaPago
{
    public MetodoPago Metodo => MetodoPago.Tarjeta;

    public ResultadoPago Procesar(decimal total, SolicitudPago solicitud, DatosNegocio negocio)
    {
        var voucher = (solicitud.Referencia ?? string.Empty).Trim();
        if (voucher.Length > 40) throw new ErrorDeNegocio("El número de voucher es demasiado largo.");
        return new ResultadoPago(Metodo, total, 0m, null, null, null, voucher.Length == 0 ? null : voucher);
    }
}

public sealed class FabricaEstrategiasPago : IFabricaEstrategiasPago
{
    private readonly Dictionary<MetodoPago, IEstrategiaPago> _estrategias;

    public FabricaEstrategiasPago(IEnumerable<IEstrategiaPago> estrategias)
    {
        _estrategias = estrategias.ToDictionary(e => e.Metodo);
    }

    public IEstrategiaPago Crear(MetodoPago metodo) =>
        _estrategias.TryGetValue(metodo, out var estrategia)
            ? estrategia
            : throw new ErrorDeNegocio("Método de pago no válido.");
}
