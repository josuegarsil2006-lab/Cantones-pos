#nullable enable
using Cantones.Application.Documentos;
using Cantones.Application.Pagos;
using Cantones.Domain;
using Cantones.Domain.Entidades;

namespace Cantones.Application.Interfaces;

// CONTRATOS ESCRITOS A MANO. La IA no puede cambiar estas firmas (ver CLAUDE.md, regla 2).

public interface IServicioHash
{
    string Hashear(string contrasena);
    bool Verificar(string hash, string contrasena);
}

public interface IReloj
{
    DateTime Ahora { get; }
}

/// <summary>Patrón Strategy: cada método de pago valida y calcula el cobro a su manera.</summary>
public interface IEstrategiaPago
{
    MetodoPago Metodo { get; }
    ResultadoPago Procesar(decimal total, SolicitudPago solicitud, DatosNegocio negocio);
}

/// <summary>Patrón Factory: elige la estrategia según el método que tocó el cajero.</summary>
public interface IFabricaEstrategiasPago
{
    IEstrategiaPago Crear(MetodoPago metodo);
}

/// <summary>Patrón Factory: arma la factura, la hoja de entrega del delivery y la comanda de 80 mm.</summary>
public interface IFabricaDocumentos
{
    DocumentoImpresion CrearFactura(Factura factura, DatosNegocio negocio);
    DocumentoImpresion CrearHojaEntrega(Factura factura, DatosNegocio negocio);
    DocumentoImpresion CrearPrefactura(Pedido pedido, DatosNegocio negocio, DateTime ahora);
    DocumentoImpresion CrearComanda(Pedido pedido, IReadOnlyList<(string Nombre, int Cantidad, string Modificadores, string? Nota)> lineas, DateTime ahora);
}
