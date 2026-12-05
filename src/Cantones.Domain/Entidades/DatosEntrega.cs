#nullable enable
namespace Cantones.Domain.Entidades;

/// <summary>Datos del delivery. Se guarda junto al pedido (tipo valor).</summary>
public sealed record DatosEntrega(string Telefono, string Direccion, string? Referencia, decimal CostoEnvio, string? Repartidor)
{
    public bool EstaCompleta => !string.IsNullOrWhiteSpace(Telefono) && !string.IsNullOrWhiteSpace(Direccion);

    public static DatosEntrega Crear(string telefono, string direccion, string? referencia, decimal costoEnvio, string? repartidor)
    {
        if (costoEnvio < 0) throw new ErrorDeNegocio("El costo de envío no puede ser negativo.");
        return new DatosEntrega((telefono ?? "").Trim(), (direccion ?? "").Trim(),
            string.IsNullOrWhiteSpace(referencia) ? null : referencia.Trim(), Dinero.Redondear(costoEnvio),
            string.IsNullOrWhiteSpace(repartidor) ? null : repartidor.Trim());
    }
}
