#nullable enable
namespace Cantones.Domain.Entidades;

public sealed class FacturaItem
{
    private FacturaItem() { }

    internal FacturaItem(string nombre, decimal precioUnitario, int cantidad, string modificadores, string? nota)
    {
        Nombre = nombre;
        PrecioUnitario = precioUnitario;
        Cantidad = cantidad;
        Modificadores = modificadores;
        Nota = nota;
    }

    public int Id { get; private set; }
    public int FacturaId { get; private set; }
    public string Nombre { get; private set; } = string.Empty;
    public decimal PrecioUnitario { get; private set; }
    public int Cantidad { get; private set; }
    public string Modificadores { get; private set; } = string.Empty;
    public string? Nota { get; private set; }
    public decimal Subtotal => Dinero.Redondear(PrecioUnitario * Cantidad);

    internal void FijarId(int id, int facturaId)
    {
        Id = id;
        FacturaId = facturaId;
    }
}

/// <summary>Resultado del cobro que calcula una estrategia de pago.</summary>
public sealed record ResultadoPago(MetodoPago Metodo, decimal MontoRecibido, decimal Cambio,
    decimal? MontoDolares, decimal? TipoCambio, string? Banco, string? Referencia)
{
    /// <summary>Parte del total que cubre este pago (en córdobas).</summary>
    public decimal Aplicado => Dinero.Redondear(MontoRecibido - Cambio);

    public string NombreMetodo => Nombre(Metodo);

    public static string Nombre(MetodoPago m) => m switch
    {
        MetodoPago.EfectivoCordobas => "Efectivo",
        MetodoPago.EfectivoDolares => "Efectivo Dólares",
        MetodoPago.Transferencia => "Transferencia",
        _ => "Tarjeta",
    };
}

/// <summary>Un pago dentro de la factura (una factura puede pagarse con varios métodos).</summary>
public sealed class FacturaPago
{
    private FacturaPago() { }

    internal FacturaPago(ResultadoPago r)
    {
        Metodo = r.Metodo;
        MontoRecibido = r.MontoRecibido;
        Cambio = r.Cambio;
        Aplicado = r.Aplicado;
        MontoDolares = r.MontoDolares;
        TipoCambio = r.TipoCambio;
        Banco = r.Banco;
        Referencia = r.Referencia;
    }

    public int Id { get; private set; }
    public int FacturaId { get; private set; }
    public MetodoPago Metodo { get; private set; }
    public decimal MontoRecibido { get; private set; }
    public decimal Cambio { get; private set; }
    public decimal Aplicado { get; private set; }
    public decimal? MontoDolares { get; private set; }
    public decimal? TipoCambio { get; private set; }
    public string? Banco { get; private set; }
    public string? Referencia { get; private set; }
    public string NombreMetodo => ResultadoPago.Nombre(Metodo);

    internal void FijarId(int id, int facturaId)
    {
        Id = id;
        FacturaId = facturaId;
    }
}

public sealed partial class Factura
{
    private readonly List<FacturaItem> _items = new();
    private readonly List<FacturaPago> _pagos = new();

    private Factura() { }

    public int Id { get; private set; }
    public DateTime Fecha { get; private set; }
    public int PedidoId { get; private set; }
    public TipoOrden Tipo { get; private set; }
    public string Titulo { get; private set; } = string.Empty;
    public int? NumeroMesa { get; private set; }
    public int NumeroOrden { get; private set; }
    public string? NombreCliente { get; private set; }
    public int UsuarioId { get; private set; }
    public string NombreEmpleado { get; private set; } = string.Empty;
    public int? CobradoPorId { get; private set; }
    public string? CobradoPor { get; private set; }
    public decimal Subtotal { get; private set; }
    public decimal Descuento { get; private set; }
    public string? MotivoDescuento { get; private set; }
    public string? DescuentoAutorizadoPor { get; private set; }
    public decimal CostoEnvio { get; private set; }
    public decimal Total { get; private set; }

    /// <summary>Lo vendido de verdad: sin el envío, que es del motorista y no del negocio.</summary>
    public decimal Venta => Dinero.Redondear(Total - CostoEnvio);

    /// <summary>Cuánto del envío entró en efectivo en córdobas (ese dinero sale de la caja para el motorista).</summary>
    public decimal EnvioEnEfectivo => Dinero.Redondear(Math.Min(CostoEnvio,
        Pagos.Where(p => p.Metodo == MetodoPago.EfectivoCordobas).Sum(p => p.Aplicado)));

    /// <summary>Los pagos sin el envío: se le quita primero al efectivo en córdobas, luego dólares, transferencia y tarjeta.</summary>
    public IReadOnlyList<(string Nombre, MetodoPago Metodo, decimal Valor)> PagosSinEnvio()
    {
        var resto = CostoEnvio;
        var lista = new List<(string, MetodoPago, decimal)>();
        foreach (var p in Pagos.OrderBy(p => p.Metodo switch { MetodoPago.EfectivoCordobas => 0, MetodoPago.EfectivoDolares => 1, MetodoPago.Transferencia => 2, _ => 3 }))
        {
            var quitar = Math.Min(resto, p.Aplicado);
            resto -= quitar;
            lista.Add((p.NombreMetodo, p.Metodo, Dinero.Redondear(p.Aplicado - quitar)));
        }
        return lista;
    }
    /// <summary>Método principal (el de mayor monto). Si hay varios, la factura es "Mixto".</summary>
    public MetodoPago Metodo { get; private set; }
    public decimal MontoRecibido { get; private set; }
    public decimal Cambio { get; private set; }
    public decimal? MontoDolares { get; private set; }
    public decimal? TipoCambio { get; private set; }
    public string? Banco { get; private set; }
    public string? Referencia { get; private set; }
    public DatosEntrega? Entrega { get; private set; }
    public string? ClaveIdempotencia { get; private set; }
    public bool Anulada { get; private set; }
    public DateTime? FechaAnulacion { get; private set; }
    public string? MotivoAnulacion { get; private set; }
    public string? AnuladaPor { get; private set; }
    public string? AnulacionAutorizadaPor { get; private set; }
    public int Reimpresiones { get; private set; }
    /// <summary>Pendiente = fiado (se entregó y se cobra después).</summary>
    public EstadoPago EstadoPago { get; private set; } = EstadoPago.Pagada;
    public DateTime? FechaPago { get; private set; }
    public string? CobradoPendientePor { get; private set; }
    public bool EsPendiente => EstadoPago == EstadoPago.Pendiente;
    public IReadOnlyList<FacturaItem> Items => _items;
    public IReadOnlyList<FacturaPago> Pagos => _pagos;

    internal void FijarId(int id)
    {
        Id = id;
        var n = 0;
        foreach (var i in _items) i.FijarId(++n, id);
        foreach (var p in _pagos) p.FijarId(++n, id);
    }

    public bool EsMixta => _pagos.Count > 1;
    public string NombreMetodo => EsPendiente ? "Pendiente" : EsMixta ? "Mixto" : ResultadoPago.Nombre(Metodo);
    /// <summary>Efectivo en córdobas que entró a la gaveta con esta factura (lo recibido menos el vuelto).</summary>
    public decimal EfectivoCordobasNeto => _pagos.Where(p => p.Metodo == MetodoPago.EfectivoCordobas).Sum(p => p.MontoRecibido)
        - _pagos.Sum(p => p.Cambio);

    /// <summary>Compatibilidad: factura con un solo pago.</summary>
    public static Factura DesdePedido(Pedido pedido, ResultadoPago pago, DateTime ahora) =>
        Crear(pedido, new[] { pago }, ahora, null, null, null);

    /// <summary>Crea la factura de una cuenta cobrada. Copia los datos para que no cambien después.</summary>
    public static Factura Crear(Pedido pedido, IReadOnlyList<ResultadoPago> pagos, DateTime ahora,
        int? cobradoPorId, string? cobradoPor, string? clave)
    {
        if (pagos.Count == 0) throw new ErrorDeNegocio("Falta el pago.");
        ValidarCobertura(pagos, pedido.Total);
        var f = Base(pedido, ahora, cobradoPorId, cobradoPor, clave);
        f.AplicarPagos(pagos);
        f.FechaPago = ahora;
        return f;
    }

    /// <summary>Factura "pendiente de pago" (fiado): se entrega ahora y se cobra después. Necesita el nombre de quién debe.</summary>
    public static Factura CrearPendiente(Pedido pedido, DateTime ahora, int? cobradoPorId, string? cobradoPor, string? clave)
    {
        if (string.IsNullOrWhiteSpace(pedido.NombreCliente) || pedido.NombreCliente.Trim().Length < 2)
            throw new ErrorDeNegocio("Para dejarla pendiente escribí el nombre de quién la debe.");
        var f = Base(pedido, ahora, cobradoPorId, cobradoPor, clave);
        f.EstadoPago = EstadoPago.Pendiente;
        f.Metodo = MetodoPago.EfectivoCordobas;
        return f;
    }

    /// <summary>Cobra un fiado: registra los pagos y la marca pagada con la fecha de hoy.</summary>
    public void CobrarPendiente(IReadOnlyList<ResultadoPago> pagos, string cobradoPor, DateTime ahora)
    {
        if (Anulada) throw new ErrorDeNegocio("Esa factura está anulada.");
        if (!EsPendiente) throw new ErrorDeNegocio("Esa factura ya está pagada.");
        if (pagos.Count == 0) throw new ErrorDeNegocio("Falta el pago.");
        ValidarCobertura(pagos, Total);
        AplicarPagos(pagos);
        EstadoPago = EstadoPago.Pagada;
        FechaPago = ahora;
        CobradoPendientePor = cobradoPor;
    }

    private static void ValidarCobertura(IReadOnlyList<ResultadoPago> pagos, decimal total)
    {
        var cubierto = Dinero.Redondear(pagos.Sum(p => p.Aplicado));
        if (cubierto != total) throw new ErrorDeNegocio($"Los pagos suman C${cubierto:0.00} y la cuenta es C${total:0.00}.");
    }

    private static Factura Base(Pedido pedido, DateTime ahora, int? cobradoPorId, string? cobradoPor, string? clave)
    {
        var f = new Factura
        {
            Fecha = ahora, PedidoId = pedido.Id, Tipo = pedido.Tipo, Titulo = pedido.Titulo,
            NumeroMesa = pedido.NumeroMesa, NumeroOrden = pedido.Numero, NombreCliente = pedido.NombreCliente,
            UsuarioId = pedido.UsuarioId, NombreEmpleado = pedido.NombreEmpleado, CobradoPorId = cobradoPorId,
            CobradoPor = cobradoPor, ClaveIdempotencia = clave,
        };
        f.CopiarMontos(pedido);
        foreach (var i in pedido.Items)
            f._items.Add(new FacturaItem(i.Nombre, i.PrecioUnitario, i.Cantidad, i.Modificadores, i.Nota));
        return f;
    }

    private void CopiarMontos(Pedido p)
    {
        Subtotal = p.Subtotal;
        Descuento = p.MontoDescuento;
        MotivoDescuento = p.MotivoDescuento;
        DescuentoAutorizadoPor = p.DescuentoAutorizadoPor;
        CostoEnvio = p.CostoEnvio;
        Total = p.Total;
        Entrega = p.Entrega;
    }

    private void AplicarPagos(IReadOnlyList<ResultadoPago> pagos)
    {
        foreach (var p in pagos) _pagos.Add(new FacturaPago(p));
        var principal = pagos.OrderByDescending(p => p.Aplicado).First();
        Metodo = principal.Metodo;
        MontoRecibido = Dinero.Redondear(pagos.Sum(p => p.MontoRecibido));
        Cambio = Dinero.Redondear(pagos.Sum(p => p.Cambio));
        MontoDolares = pagos.FirstOrDefault(p => p.MontoDolares is not null)?.MontoDolares;
        TipoCambio = pagos.FirstOrDefault(p => p.TipoCambio is not null)?.TipoCambio;
        Banco = pagos.FirstOrDefault(p => p.Banco is not null)?.Banco;
        Referencia = pagos.FirstOrDefault(p => p.Referencia is not null)?.Referencia;
    }

    /// <summary>Anular nunca borra: deja la factura marcada con motivo, quién la anuló y quién lo autorizó.</summary>
    public void Anular(string motivo, string anuladaPor, string autorizadaPor, DateTime ahora)
    {
        if (Anulada) throw new ErrorDeNegocio("Esa factura ya está anulada.");
        if (string.IsNullOrWhiteSpace(motivo) || motivo.Trim().Length < 10)
            throw new ErrorDeNegocio("Escribí el motivo de la anulación (mínimo 10 letras).");
        Anulada = true;
        MotivoAnulacion = motivo.Trim();
        AnuladaPor = anuladaPor;
        AnulacionAutorizadaPor = autorizadaPor;
        FechaAnulacion = ahora;
    }

    public void RegistrarReimpresion() => Reimpresiones++;

    public string EtiquetaTipo => Tipo switch
    {
        TipoOrden.Mesa => $"Local · Mesa {NumeroMesa}",
        TipoOrden.ParaLlevar => $"Para llevar · Pedido {NumeroOrden}",
        TipoOrden.Delivery => $"Delivery · Delivery {NumeroOrden}",
        _ => "Local",
    };
}
