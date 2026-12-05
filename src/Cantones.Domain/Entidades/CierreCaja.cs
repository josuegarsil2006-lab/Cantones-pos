#nullable enable
namespace Cantones.Domain.Entidades;

/// <summary>Gasto pagado con dinero de la caja (gas, hielo, luz…). Se resta del efectivo esperado del cierre.</summary>
public sealed class Gasto : Entidad
{
    private Gasto() { }

    public Gasto(string concepto, decimal monto, int usuarioId, string usuario, DateTime fecha)
    {
        if (string.IsNullOrWhiteSpace(concepto) || concepto.Trim().Length < 3) throw new ErrorDeNegocio("Escribí el concepto. Ejemplo: factura de gas.");
        if (monto <= 0) throw new ErrorDeNegocio("El monto tiene que ser mayor a cero.");
        Concepto = concepto.Trim().Length > 200 ? concepto.Trim()[..200] : concepto.Trim();
        Monto = Dinero.Redondear(monto);
        UsuarioId = usuarioId;
        Usuario = usuario;
        Fecha = fecha;
    }

    public DateTime Fecha { get; private set; }
    public string Concepto { get; private set; } = string.Empty;
    public decimal Monto { get; private set; }
    public int UsuarioId { get; private set; }
    public string Usuario { get; private set; } = string.Empty;
}

/// <summary>
/// Cierre de caja como el del sistema anterior: se elige el período, se cuenta el dinero (córdobas y dólares)
/// y se compara con lo que debería haber. Queda guardado y no se edita.
/// </summary>
public sealed class CierreCaja : Entidad
{
    private CierreCaja() { }

    public static CierreCaja Crear(DateTime ahora, DateTime desde, DateTime hasta, string usuario, ResumenCaja r,
        decimal contadoCordobas, decimal contadoDolares, string conteoJson, string? nota)
    {
        if (hasta <= desde) throw new ErrorDeNegocio("El final del período debe ser después del inicio.");
        if (contadoCordobas < 0 || contadoDolares < 0) throw new ErrorDeNegocio("El conteo no puede ser negativo.");
        return new CierreCaja
        {
            Fecha = ahora, Desde = desde, Hasta = hasta, Usuario = usuario, FondoInicial = r.FondoInicial,
            EfectivoCordobas = r.EfectivoCordobas, EfectivoDolares = r.EfectivoDolares, Transferencias = r.Transferencias,
            Tarjetas = r.Tarjetas, Gastos = r.Gastos, AbonosMandados = r.AbonosMandados, Pendientes = r.Pendientes,
            TotalVendido = r.TotalVendido, Facturas = r.Facturas, EsperadoCordobas = r.EsperadoCordobas,
            EsperadoDolares = r.EsperadoDolares, ContadoCordobas = Dinero.Redondear(contadoCordobas),
            ContadoDolares = Dinero.Redondear(contadoDolares), TipoCambio = r.TipoCambio,
            Diferencia = r.Diferencia(contadoCordobas, contadoDolares), ConteoJson = conteoJson,
            Nota = string.IsNullOrWhiteSpace(nota) ? null : nota.Trim().Length > 500 ? nota.Trim()[..500] : nota.Trim(),
        };
    }

    public DateTime Fecha { get; private set; }
    public DateTime Desde { get; private set; }
    public DateTime Hasta { get; private set; }
    public string Usuario { get; private set; } = string.Empty;
    public decimal FondoInicial { get; private set; }
    public decimal EfectivoCordobas { get; private set; }
    public decimal EfectivoDolares { get; private set; }
    public decimal Transferencias { get; private set; }
    public decimal Tarjetas { get; private set; }
    public decimal Gastos { get; private set; }
    public decimal AbonosMandados { get; private set; }
    public decimal Pendientes { get; private set; }
    public decimal TotalVendido { get; private set; }
    public int Facturas { get; private set; }
    public decimal EsperadoCordobas { get; private set; }
    public decimal EsperadoDolares { get; private set; }
    public decimal ContadoCordobas { get; private set; }
    public decimal ContadoDolares { get; private set; }
    public decimal TipoCambio { get; private set; }
    /// <summary>Positivo = sobra dinero; negativo = falta (en córdobas, los dólares convertidos).</summary>
    public decimal Diferencia { get; private set; }
    public string ConteoJson { get; private set; } = "{}";
    public string? Nota { get; private set; }
}

/// <summary>
/// Números del período, calculados con las facturas, los gastos y los abonos de mandados (sin guardar nada).
/// Efectivo en córdobas = lo recibido en C$ menos todo el vuelto (el vuelto siempre se da en córdobas).
/// </summary>
public sealed record ResumenCaja(decimal FondoInicial, decimal EfectivoCordobas, decimal EfectivoDolares, decimal TipoCambio,
    decimal Transferencias, decimal Tarjetas, decimal Gastos, decimal AbonosMandados, decimal Pendientes, decimal FiadosCobrados,
    decimal TotalVendido, int Facturas, int Anuladas, decimal MontoAnulado, decimal Descuentos, decimal Envios)
{
    public decimal EsperadoCordobas => Dinero.Redondear(FondoInicial + EfectivoCordobas + AbonosMandados - Gastos);
    public decimal EsperadoDolares => Dinero.Redondear(EfectivoDolares);

    public decimal Diferencia(decimal contadoCordobas, decimal contadoDolares) =>
        Dinero.Redondear(contadoCordobas - EsperadoCordobas + (contadoDolares - EsperadoDolares) * TipoCambio);
}
