#nullable enable
using Cantones.Application.Ajustes;
using Cantones.Application.Dtos;
using Cantones.Application.Interfaces;
using Cantones.Application.Pagos;
using Cantones.Application.Seguridad;
using Cantones.Domain;
using Cantones.Domain.Entidades;

namespace Cantones.Application.CasosDeUso;

/// <summary>
/// Cobro: uno o varios pagos y una clave única para que nunca se cobre dos veces.
/// Pendiente = fiado: no lleva pagos pero sí el nombre de quién debe (se cobra después en "Fiados").
/// </summary>
public sealed record CobroCmd(IReadOnlyList<SolicitudPago>? Pagos, string? ClaveIdempotencia, bool Pendiente = false, string? NombreCliente = null);

public sealed record PagoResumenDto(string Metodo, decimal Aplicado, decimal Recibido, decimal Cambio, decimal? Dolares);

public sealed record CobroResultadoDto(int FacturaId, decimal Total, decimal MontoRecibido, decimal Cambio, string Metodo,
    IReadOnlyList<PagoResumenDto> Pagos, bool YaEstabaCobrado, bool Pendiente = false, bool AbrirGaveta = false);

public sealed class ServicioCobro
{
    private readonly IRepositorioPedidos _pedidos;
    private readonly IRepositorioFacturas _facturas;
    private readonly IUnidadDeTrabajo _uow;
    private readonly IReloj _reloj;
    private readonly IFabricaEstrategiasPago _pagos;
    private readonly AlmacenAjustes _ajustes;
    private readonly IDatos _datos;
    private readonly ServicioAuditoria _auditoria;
    private readonly IEventos _eventos;

    public ServicioCobro(IRepositorioPedidos pedidos, IRepositorioFacturas facturas, IUnidadDeTrabajo uow, IReloj reloj,
        IFabricaEstrategiasPago pagos, AlmacenAjustes ajustes, IDatos datos, ServicioAuditoria auditoria, IEventos eventos)
    {
        _pedidos = pedidos;
        _facturas = facturas;
        _uow = uow;
        _reloj = reloj;
        _pagos = pagos;
        _ajustes = ajustes;
        _datos = datos;
        _auditoria = auditoria;
        _eventos = eventos;
    }

    public async Task<CobroResultadoDto> CobrarAsync(int pedidoId, CobroCmd cmd, ContextoUsuario quien, CancellationToken ct)
    {
        quien.Exigir(Permiso.CrearVentas);
        var clave = ValidarClave(cmd.ClaveIdempotencia);
        if (clave is not null && await _datos.PrimeroAsync(_datos.Consulta<Factura>().Where(f => f.ClaveIdempotencia == clave), ct) is { } previa)
            return Resultado(previa, true);
        var pedido = await _pedidos.ObtenerAsync(pedidoId, ct) ?? throw new ErrorDeNegocio("Esa cuenta ya no existe.");
        if (pedido.Estado != EstadoPedido.Abierto) throw new ErrorDeNegocio("Esa cuenta ya fue cobrada o cancelada.");
        var factura = cmd.Pendiente ? CrearPendiente(pedido, cmd, quien, clave) : CrearPagada(pedido, cmd, quien, clave);
        _facturas.Agregar(factura);
        await AnotarPedidoDelClienteAsync(pedido, ct);
        await _uow.GuardarCambiosAsync(ct);
        await Auditar(factura, quien, ct);
        _eventos.Publicar("pedidos");
        _eventos.Publicar("caja");
        return Resultado(factura, false);
    }

    /// <summary>Si la cuenta tiene cliente, lo guarda en la base de clientes (o lo actualiza) y le suma el pedido.</summary>
    private async Task AnotarPedidoDelClienteAsync(Pedido pedido, CancellationToken ct)
    {
        var nombre = pedido.NombreCliente;
        if (string.IsNullOrWhiteSpace(nombre)) return;
        var tel = string.IsNullOrWhiteSpace(pedido.Entrega?.Telefono) ? null : pedido.Entrega!.Telefono.Trim();
        var c = tel is not null
            ? await _datos.PrimeroAsync(_datos.Consulta<Cliente>().Where(x => x.Telefono == tel), ct)
            : await _datos.PrimeroAsync(_datos.Consulta<Cliente>().Where(x => x.Nombre == nombre && x.Telefono == null), ct);
        if (c is null)
        {
            c = new Cliente(nombre, tel, pedido.Entrega?.Direccion, pedido.Entrega?.Referencia, null, _reloj.Ahora);
            _datos.Agregar(c);
        }
        c.RegistrarPedido(_reloj.Ahora);
    }

    private Factura CrearPagada(Pedido pedido, CobroCmd cmd, ContextoUsuario quien, string? clave)
    {
        var resultados = CalcularPagos(pedido.Total, cmd.Pagos ?? Array.Empty<SolicitudPago>());
        if (!string.IsNullOrWhiteSpace(cmd.NombreCliente)) pedido.AsignarCliente(cmd.NombreCliente, pedido.Entrega);
        pedido.MarcarCobrado();
        return Factura.Crear(pedido, resultados, _reloj.Ahora, quien.Id, quien.NombreCompleto, clave);
    }

    private Factura CrearPendiente(Pedido pedido, CobroCmd cmd, ContextoUsuario quien, string? clave)
    {
        if (!_ajustes.Ventas.PermitirFiado) throw new ErrorDeNegocio("Dejar cuentas pendientes de pago está desactivado en Ajustes.");
        var nombre = string.IsNullOrWhiteSpace(cmd.NombreCliente) ? pedido.NombreCliente : cmd.NombreCliente;
        pedido.AsignarCliente(nombre, pedido.Entrega);
        pedido.MarcarCobrado();
        return Factura.CrearPendiente(pedido, _reloj.Ahora, quien.Id, quien.NombreCompleto, clave);
    }

    /// <summary>Cobra una factura que quedó pendiente (fiado). Cualquiera con permiso de cobrar fiados puede hacerlo.</summary>
    public async Task<CobroResultadoDto> CobrarPendienteAsync(int facturaId, CobroCmd cmd, ContextoUsuario quien, CancellationToken ct)
    {
        quien.Exigir(Permiso.CobrarFiados);
        var f = await _facturas.ObtenerAsync(facturaId, ct) ?? throw new ErrorDeNegocio("Esa factura no existe.");
        var resultados = CalcularPagos(f.Total, cmd.Pagos ?? Array.Empty<SolicitudPago>());
        f.CobrarPendiente(resultados, quien.NombreCompleto, _reloj.Ahora);
        await _uow.GuardarCambiosAsync(ct);
        var pagos = string.Join(" + ", f.Pagos.Select(p => $"{p.NombreMetodo} C${p.Aplicado:0.00}"));
        await _auditoria.RegistrarAsync(quien, "Fiados", "Cobrar fiado", $"Factura {f.Id:00000} · {f.NombreCliente} · C${f.Total:0.00}", pagos,
            NivelAuditoria.Info, ct);
        _eventos.Publicar("caja");
        return Resultado(f, false);
    }

    private static string? ValidarClave(string? clave)
    {
        if (string.IsNullOrWhiteSpace(clave)) return null;
        var c = clave.Trim();
        if (c.Length > 64 || !c.All(ch => char.IsLetterOrDigit(ch) || ch == '-')) throw new ErrorDeNegocio("Clave de cobro no válida.");
        return c;
    }

    /// <summary>Primero transferencias y tarjetas (monto exacto); el efectivo va al final y es el único que da vuelto.</summary>
    public List<ResultadoPago> CalcularPagos(decimal total, IReadOnlyList<SolicitudPago> solicitudes)
    {
        if (solicitudes is null || solicitudes.Count == 0) throw new ErrorDeNegocio("Elegí cómo paga el cliente.");
        if (solicitudes.Count > 4) throw new ErrorDeNegocio("Máximo 4 pagos por factura.");
        if (solicitudes.Count > 1 && !_ajustes.Ventas.PermitirPagosMixtos) throw new ErrorDeNegocio("Los pagos mixtos están desactivados en Ajustes.");
        var negocio = _ajustes.DatosFactura();
        var ordenados = solicitudes.OrderBy(s => EsEfectivo(s.Metodo) ? 1 : 0).ToList();
        var restante = total;
        var lista = new List<ResultadoPago>();
        for (var i = 0; i < ordenados.Count; i++)
        {
            if (restante <= 0) throw new ErrorDeNegocio("Sobra un pago: la cuenta ya quedó cubierta.");
            var r = Procesar(ordenados[i], restante, i == ordenados.Count - 1, negocio);
            lista.Add(r);
            restante = Dinero.Redondear(restante - r.Aplicado);
        }
        if (restante > 0) throw new ErrorDeNegocio($"Faltan C${restante:0.00} para completar el pago.");
        return lista;
    }

    private ResultadoPago Procesar(SolicitudPago s, decimal restante, bool esUltimo, DatosNegocio negocio)
    {
        if (!EsEfectivo(s.Metodo))
        {
            var monto = Dinero.Redondear(s.MontoRecibido ?? restante);
            if (monto <= 0 || monto > restante) throw new ErrorDeNegocio("El monto de la transferencia o tarjeta no es válido.");
            return _pagos.Crear(s.Metodo).Procesar(monto, s, negocio);
        }
        if (esUltimo) return _pagos.Crear(s.Metodo).Procesar(restante, s, negocio);
        return Parcial(s, restante, negocio.TipoCambioDolar);
    }

    private static ResultadoPago Parcial(SolicitudPago s, decimal restante, decimal tasa)
    {
        if (s.Metodo == MetodoPago.EfectivoDolares)
        {
            var dolares = Dinero.Redondear(s.MontoDolares ?? 0);
            var equivalente = Dinero.Redondear(dolares * tasa);
            if (dolares <= 0 || equivalente > restante) throw new ErrorDeNegocio("Con varios pagos, el efectivo que da vuelto va de último.");
            return new ResultadoPago(MetodoPago.EfectivoDolares, equivalente, 0, dolares, tasa, null, null);
        }
        var recibido = Dinero.Redondear(s.MontoRecibido ?? 0);
        if (recibido <= 0 || recibido > restante) throw new ErrorDeNegocio("Con varios pagos, el efectivo que da vuelto va de último.");
        return new ResultadoPago(MetodoPago.EfectivoCordobas, recibido, 0, null, null, null, null);
    }

    private static bool EsEfectivo(MetodoPago m) => m is MetodoPago.EfectivoCordobas or MetodoPago.EfectivoDolares;

    private async Task Auditar(Factura f, ContextoUsuario quien, CancellationToken ct)
    {
        var pagos = f.EsPendiente ? $"PENDIENTE DE PAGO · {f.NombreCliente}" : string.Join(" + ", f.Pagos.Select(p => $"{p.NombreMetodo} C${p.Aplicado:0.00}"));
        await _auditoria.RegistrarAsync(quien, "Ventas", f.EsPendiente ? "Dejar pendiente" : "Cobrar", $"Factura {f.Id:00000} · {f.Titulo} · C${f.Total:0.00}", pagos,
            NivelAuditoria.Info, ct);
    }

    private static CobroResultadoDto Resultado(Factura f, bool previa) => new(f.Id, f.Total, f.MontoRecibido, f.Cambio, f.NombreMetodo,
        f.Pagos.Select(p => new PagoResumenDto(p.NombreMetodo, p.Aplicado, p.MontoRecibido, p.Cambio, p.MontoDolares)).ToList(), previa,
        f.EsPendiente, f.Pagos.Any(p => EsEfectivo(p.Metodo)));
}
