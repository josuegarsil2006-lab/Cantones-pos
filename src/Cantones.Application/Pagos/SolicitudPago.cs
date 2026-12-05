#nullable enable
using Cantones.Domain;

namespace Cantones.Application.Pagos;

public sealed record SolicitudPago(MetodoPago Metodo, decimal? MontoRecibido, decimal? MontoDolares, string? Banco, string? Referencia);
