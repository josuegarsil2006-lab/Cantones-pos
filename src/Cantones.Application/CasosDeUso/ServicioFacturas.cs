#nullable enable
using Cantones.Application.Ajustes;
using Cantones.Application.Documentos;
using Cantones.Application.Dtos;
using Cantones.Application.Interfaces;
using Cantones.Application.Seguridad;
using Cantones.Domain;
using Cantones.Domain.Entidades;

namespace Cantones.Application.CasosDeUso;

public sealed record FiltroFacturas(string? Texto, DateTime? Desde, DateTime? Hasta, MetodoPago? Metodo, TipoOrden? Tipo,
    string? Estado, int Pagina = 1, int PorPagina = 25);

public sealed record TotalesFacturas(int Cantidad, decimal Vendido, int Anuladas, decimal MontoAnulado, decimal Descuentos);

public sealed record BusquedaFacturasDto(IReadOnlyList<FacturaResumenDto> Elementos, int Total, int Pagina, int PorPagina, TotalesFacturas Totales);

public sealed record FacturaDetalleDto(FacturaResumenDto Resumen, IReadOnlyList<ItemFacturaDto> Items, IReadOnlyList<PagoResumenDto> Pagos,
    decimal Subtotal, decimal Descuento, string? MotivoDescuento, string? DescuentoAutorizadoPor, decimal CostoEnvio,
    DateTime? FechaAnulacion, string? MotivoAnulacion, string? AnuladaPor, string? AnulacionAutorizadaPor, string? CobradoPendientePor,
    DatosEntrega? Entrega);

public sealed record ItemFacturaDto(string Nombre, int Cantidad, decimal PrecioUnitario, decimal Subtotal, string Modificadores, string? Nota);

public sealed record AnularFacturaCmd(string Motivo, AutorizacionCmd? Autorizacion);

public sealed class ServicioFacturas
{
    private readonly IRepositorioFacturas _facturas;
    private readonly IFabricaDocumentos _documentos;
    private readonly AlmacenAjustes _ajustes;
    private readonly IReloj _reloj;
    private readonly IDatos _datos;
    private readonly IUnidadDeTrabajo _uow;
    private readonly ServicioAutorizaciones _autorizaciones;
    private readonly ServicioAuditoria _auditoria;
    private readonly IEventos _eventos;

    public ServicioFacturas(IRepositorioFacturas facturas, IFabricaDocumentos documentos, AlmacenAjustes ajustes, IReloj reloj, IDatos datos,
        IUnidadDeTrabajo uow, ServicioAutorizaciones autorizaciones, ServicioAuditoria auditoria, IEventos eventos)
    {
        _facturas = facturas;
        _documentos = documentos;
        _ajustes = ajustes;
        _reloj = reloj;
        _datos = datos;
        _uow = uow;
        _autorizaciones = autorizaciones;
        _auditoria = auditoria;
        _eventos = eventos;
    }

    public async Task<IReadOnlyList<FacturaResumenDto>> DeHoyAsync(CancellationToken ct)
    {
        var lista = await _facturas.ListarDelDiaAsync(DateOnly.FromDateTime(_reloj.Ahora), ct);
        return lista.OrderByDescending(f => f.Fecha).Select(Mapeador.AResumen).ToList();
    }

    /// <summary>Todas las facturas pendientes de pago (fiados), de cualquier fecha, la más vieja primero.</summary>
    public async Task<IReadOnlyList<FacturaResumenDto>> FiadosAsync(ContextoUsuario quien, CancellationToken ct)
    {
        quien.Exigir(Permiso.CobrarFiados);
        var lista = await _datos.ListaAsync(_datos.Consulta<Factura>().Where(f => !f.Anulada && f.EstadoPago == EstadoPago.Pendiente).OrderBy(f => f.Fecha), ct);
        return lista.Select(Mapeador.AResumen).ToList();
    }

    public async Task<BusquedaFacturasDto> BuscarAsync(FiltroFacturas f, ContextoUsuario quien, CancellationToken ct)
    {
        quien.Exigir(Permiso.VerVentas);
        var q = Filtrar(_datos.Consulta<Factura>(), f);
        if (!quien.Tiene(Permiso.VerReportes)) q = q.Where(x => x.CobradoPorId == quien.Id);
        var lista = await _datos.ListaAsync(q.OrderByDescending(x => x.Id).Take(5000), ct);
        var porPagina = Math.Clamp(f.PorPagina, 10, 100);
        var pagina = Math.Max(1, f.Pagina);
        var vigentes = lista.Where(x => !x.Anulada).ToList();
        var totales = new TotalesFacturas(vigentes.Count, vigentes.Sum(x => x.Total), lista.Count - vigentes.Count,
            lista.Where(x => x.Anulada).Sum(x => x.Total), vigentes.Sum(x => x.Descuento));
        var elementos = lista.Skip((pagina - 1) * porPagina).Take(porPagina).Select(Mapeador.AResumen).ToList();
        return new BusquedaFacturasDto(elementos, lista.Count, pagina, porPagina, totales);
    }

    private IQueryable<Factura> Filtrar(IQueryable<Factura> q, FiltroFacturas f)
    {
        var desde = (f.Desde ?? _reloj.Ahora.Date).Date;
        var hasta = (f.Hasta ?? _reloj.Ahora.Date).Date.AddDays(1);
        q = q.Where(x => x.Fecha >= desde && x.Fecha < hasta);
        if (f.Metodo is not null) q = q.Where(x => x.Metodo == f.Metodo);
        if (f.Tipo is not null) q = q.Where(x => x.Tipo == f.Tipo);
        if (f.Estado == "anuladas") q = q.Where(x => x.Anulada);
        if (f.Estado == "vigentes") q = q.Where(x => !x.Anulada);
        if (f.Estado == "pendientes") q = q.Where(x => !x.Anulada && x.EstadoPago == EstadoPago.Pendiente);
        if (string.IsNullOrWhiteSpace(f.Texto)) return q;
        var t = f.Texto.Trim();
        if (int.TryParse(t, out var numero)) return q.Where(x => x.Id == numero);
        return q.Where(x => (x.NombreCliente != null && x.NombreCliente.Contains(t)) || x.NombreEmpleado.Contains(t) ||
            (x.CobradoPor != null && x.CobradoPor.Contains(t)) || x.Titulo.Contains(t));
    }

    public async Task<FacturaDetalleDto> DetalleAsync(int id, ContextoUsuario quien, CancellationToken ct)
    {
        quien.Exigir(Permiso.VerVentas);
        var f = await Buscar(id, ct);
        if (!quien.Tiene(Permiso.VerReportes) && f.CobradoPorId != quien.Id) throw new ErrorDePermiso("ver facturas de otras personas");
        return new FacturaDetalleDto(Mapeador.AResumen(f),
            f.Items.Select(i => new ItemFacturaDto(i.Nombre, i.Cantidad, i.PrecioUnitario, i.Subtotal, i.Modificadores, i.Nota)).ToList(),
            f.Pagos.Select(p => new PagoResumenDto(p.NombreMetodo, p.Aplicado, p.MontoRecibido, p.Cambio, p.MontoDolares)).ToList(),
            f.Subtotal, f.Descuento, f.MotivoDescuento, f.DescuentoAutorizadoPor, f.CostoEnvio, f.FechaAnulacion,
            f.MotivoAnulacion, f.AnuladaPor, f.AnulacionAutorizadaPor, f.CobradoPendientePor, f.Entrega);
    }

    /// <summary>Primera impresión: original. Después, cada reimpresión sale marcada como COPIA y queda registrada.</summary>
    public async Task<DocumentoImpresion> TicketAsync(int facturaId, bool reimpresion, ContextoUsuario quien, CancellationToken ct)
    {
        var factura = await Buscar(facturaId, ct);
        if (!reimpresion) return Documento(factura, false);
        quien.Exigir(Permiso.ReimprimirFacturas);
        factura.RegistrarReimpresion();
        await _uow.GuardarCambiosAsync(ct);
        await _auditoria.RegistrarAsync(quien, "Facturas", "Reimprimir", $"Reimprimió la factura {factura.Id:00000} (copia #{factura.Reimpresiones})",
            null, NivelAuditoria.Info, ct);
        return Documento(factura, _ajustes.Factura.MarcarCopiaEnReimpresion);
    }

    private DocumentoImpresion Documento(Factura f, bool copia)
    {
        var doc = _documentos.CrearFactura(f, _ajustes.DatosFactura());
        var lineas = doc.Lineas.ToList();
        if (copia) lineas.Insert(0, LineaDocumento.Centro($"*** COPIA {f.Reimpresiones} ***", 10m));
        if (f.Anulada) lineas.Insert(0, LineaDocumento.Centro("*** FACTURA ANULADA ***", 12m));
        return doc with { Lineas = lineas };
    }

    /// <summary>Hoja de entrega del delivery (papelito para el repartidor), igual a la del sistema anterior.</summary>
    public async Task<DocumentoImpresion> HojaEntregaAsync(int facturaId, ContextoUsuario quien, CancellationToken ct)
    {
        quien.Exigir(Permiso.VerVentas);
        return _documentos.CrearHojaEntrega(await Buscar(facturaId, ct), _ajustes.DatosFactura());
    }

    /// <summary>Anular: con motivo y PIN de gerente. La factura anulada deja de contar en ventas, estadísticas y cierre.</summary>
    public async Task<FacturaDetalleDto> AnularAsync(int id, AnularFacturaCmd cmd, ContextoUsuario quien, CancellationToken ct)
    {
        var f = await Buscar(id, ct);
        if (f.Anulada) throw new ErrorDeNegocio("Esa factura ya está anulada.");
        quien.Exigir(Permiso.AnularFacturas);
        var autorizo = quien.NombreCompleto;
        f.Anular(cmd.Motivo, quien.NombreCompleto, autorizo, _reloj.Ahora);
        await _uow.GuardarCambiosAsync(ct);
        await _auditoria.RegistrarAsync(quien, "Facturas", "Anular factura", $"Anuló la factura {f.Id:00000} por C${f.Total:0.00}",
            $"Motivo: {cmd.Motivo} · Autorizó: {autorizo}", NivelAuditoria.Critico, ct);
        _eventos.Publicar("caja");
        return await DetalleAsync(id, ContextoUsuario.Sistema, ct);
    }

    private async Task<Factura> Buscar(int id, CancellationToken ct) =>
        await _datos.PrimeroAsync(_datos.Consulta<Factura>().Where(f => f.Id == id), ct) ?? throw new ErrorDeNegocio("Esa factura no existe.");
}
