#nullable enable
using System.Text.Json;
using Cantones.Application.Ajustes;
using Cantones.Application.Interfaces;
using Cantones.Application.Seguridad;
using Cantones.Domain;
using Cantones.Domain.Entidades;

namespace Cantones.Application.Administracion;

public sealed record GastoDto(int Id, DateTime Fecha, string Concepto, decimal Monto, string Usuario);
public sealed record GastoCmd(string Concepto, decimal Monto);

public sealed record ResumenCierreDto(DateTime Desde, DateTime Hasta, ResumenCaja Numeros, decimal EsperadoCordobas, decimal EsperadoDolares,
    IReadOnlyList<GastoDto> Gastos, IReadOnlyList<decimal> Billetes, IReadOnlyList<decimal> BilletesDolar, DateTime? UltimoCierre);

public sealed record CerrarCajaCmd(DateTime Desde, DateTime Hasta, decimal FondoInicial,
    Dictionary<string, int>? ConteoCordobas, Dictionary<string, int>? ConteoDolares, string? Nota);

public sealed record CierreDto(int Id, DateTime Fecha, DateTime Desde, DateTime Hasta, string Usuario, decimal FondoInicial,
    decimal EfectivoCordobas, decimal EfectivoDolares, decimal Transferencias, decimal Tarjetas, decimal Gastos, decimal AbonosMandados,
    decimal Pendientes, decimal TotalVendido, int Facturas, decimal EsperadoCordobas, decimal EsperadoDolares,
    decimal ContadoCordobas, decimal ContadoDolares, decimal TipoCambio, decimal Diferencia, string? Nota);

/// <summary>
/// Cierre de caja como el del sistema anterior (sin turnos): el gerente elige desde/hasta, pone el fondo,
/// cuenta billetes en córdobas y dólares, y el sistema dice cuánto debería haber y si sobra o falta.
/// </summary>
public sealed class ServicioCierre
{
    private readonly IDatos _datos;
    private readonly IUnidadDeTrabajo _uow;
    private readonly IReloj _reloj;
    private readonly AlmacenAjustes _ajustes;
    private readonly ServicioAuditoria _auditoria;
    private readonly IEventos _eventos;

    public ServicioCierre(IDatos datos, IUnidadDeTrabajo uow, IReloj reloj, AlmacenAjustes ajustes, ServicioAuditoria auditoria, IEventos eventos)
    {
        _datos = datos;
        _uow = uow;
        _reloj = reloj;
        _ajustes = ajustes;
        _auditoria = auditoria;
        _eventos = eventos;
    }

    public async Task<ResumenCierreDto> ResumenAsync(DateTime? desde, DateTime? hasta, decimal? fondo, ContextoUsuario quien, CancellationToken ct)
    {
        quien.Exigir(Permiso.CerrarCaja);
        var ultimo = (await _datos.ListaAsync(_datos.Consulta<CierreCaja>().OrderByDescending(c => c.Hasta).Take(1), ct)).FirstOrDefault();
        var d = desde ?? (ultimo is not null && ultimo.Hasta.Date == _reloj.Ahora.Date ? ultimo.Hasta : _reloj.Ahora.Date);
        var h = hasta ?? _reloj.Ahora;
        var r = await CalcularAsync(d, h, fondo ?? _ajustes.Caja.FondoInicial, ct);
        var gastos = await GastosAsync(d, h, ct);
        return new ResumenCierreDto(d, h, r, r.EsperadoCordobas, r.EsperadoDolares, gastos, _ajustes.Caja.Billetes, _ajustes.Caja.BilletesDolar, ultimo?.Fecha);
    }

    /// <summary>Todos los números salen de las facturas del período: las anuladas no cuentan.</summary>
    public async Task<ResumenCaja> CalcularAsync(DateTime desde, DateTime hasta, decimal fondo, CancellationToken ct)
    {
        var vendidas = await _datos.ListaAsync(_datos.Consulta<Factura>().Where(f => f.Fecha >= desde && f.Fecha < hasta), ct);
        var cobradas = await _datos.ListaAsync(_datos.Consulta<Factura>().Where(f => !f.Anulada && f.FechaPago >= desde && f.FechaPago < hasta), ct);
        var gastos = await _datos.ListaAsync(_datos.Consulta<Gasto>().Where(g => g.Fecha >= desde && g.Fecha < hasta), ct);
        var abonos = (await _datos.ListaAsync(_datos.Consulta<Mandado>(), ct)).SelectMany(m => m.Movimientos)
            .Where(x => x.Tipo == TipoMovimientoMandado.Abono && x.Fecha >= desde && x.Fecha < hasta).Sum(x => x.Monto);
        var vig = vendidas.Where(f => !f.Anulada).ToList();
        var pagos = cobradas.SelectMany(f => f.Pagos).ToList();
        var netos = cobradas.SelectMany(f => f.PagosSinEnvio()).ToList();
        var efectivo = pagos.Where(p => p.Metodo == MetodoPago.EfectivoCordobas).Sum(p => p.MontoRecibido) - cobradas.Sum(f => f.Cambio)
            - cobradas.Sum(f => f.EnvioEnEfectivo);
        return new ResumenCaja(Dinero.Redondear(fondo), Dinero.Redondear(efectivo),
            Dinero.Redondear(pagos.Where(p => p.Metodo == MetodoPago.EfectivoDolares).Sum(p => p.MontoDolares ?? 0)),
            _ajustes.Moneda.TipoCambioDolar, Neto(netos, MetodoPago.Transferencia), Neto(netos, MetodoPago.Tarjeta),
            Dinero.Redondear(gastos.Sum(g => g.Monto)), Dinero.Redondear(abonos), vig.Where(f => f.EsPendiente).Sum(f => f.Venta),
            cobradas.Where(f => f.Fecha < desde).Sum(f => f.Venta), vig.Sum(f => f.Venta), vig.Count,
            vendidas.Count(f => f.Anulada), vendidas.Where(f => f.Anulada).Sum(f => f.Total), vig.Sum(f => f.Descuento), vig.Sum(f => f.CostoEnvio));
    }

    private static decimal Neto(IEnumerable<(string Nombre, MetodoPago Metodo, decimal Valor)> pagos, MetodoPago m) => Dinero.Redondear(pagos.Where(p => p.Metodo == m).Sum(p => p.Valor));

    private static decimal Suma(IEnumerable<FacturaPago> pagos, MetodoPago m) => Dinero.Redondear(pagos.Where(p => p.Metodo == m).Sum(p => p.Aplicado));

    public async Task<CierreDto> CerrarAsync(CerrarCajaCmd cmd, ContextoUsuario quien, CancellationToken ct)
    {
        quien.Exigir(Permiso.CerrarCaja);
        if (cmd.FondoInicial < 0) throw new ErrorDeNegocio("El fondo inicial no puede ser negativo.");
        var r = await CalcularAsync(cmd.Desde, cmd.Hasta, cmd.FondoInicial, ct);
        var cordobas = Contar(cmd.ConteoCordobas, _ajustes.Caja.Billetes);
        var dolares = Contar(cmd.ConteoDolares, _ajustes.Caja.BilletesDolar);
        var json = JsonSerializer.Serialize(new { cordobas = cmd.ConteoCordobas, dolares = cmd.ConteoDolares });
        var cierre = CierreCaja.Crear(_reloj.Ahora, cmd.Desde, cmd.Hasta, quien.NombreCompleto, r, cordobas, dolares, json, cmd.Nota);
        _datos.Agregar(cierre);
        await _uow.GuardarCambiosAsync(ct);
        var nivel = cierre.Diferencia == 0 ? NivelAuditoria.Info : NivelAuditoria.Advertencia;
        await _auditoria.RegistrarAsync(quien, "Caja", "Cierre de caja", $"Vendido C${r.TotalVendido:N2} · diferencia C${cierre.Diferencia:N2}",
            $"{cmd.Desde:dd/MM HH:mm} a {cmd.Hasta:dd/MM HH:mm} · contado C${cordobas:N2} + US${dolares:N2}", nivel, ct);
        _eventos.Publicar("caja");
        return ADto(cierre);
    }

    /// <summary>Suma billetes × cantidad. Solo se aceptan las denominaciones conocidas.</summary>
    private static decimal Contar(Dictionary<string, int>? conteo, IReadOnlyList<decimal> validas)
    {
        if (conteo is null) return 0;
        var total = 0m;
        foreach (var (clave, cantidad) in conteo)
        {
            if (!decimal.TryParse(clave, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var d) || !validas.Contains(d))
                throw new ErrorDeNegocio($"Billete no válido: {clave}.");
            if (cantidad < 0 || cantidad > 100000) throw new ErrorDeNegocio("Revisá la cantidad de billetes.");
            total += d * cantidad;
        }
        return total;
    }

    public async Task<IReadOnlyList<CierreDto>> HistorialAsync(ContextoUsuario quien, CancellationToken ct)
    {
        quien.Exigir(Permiso.CerrarCaja);
        var lista = await _datos.ListaAsync(_datos.Consulta<CierreCaja>().OrderByDescending(c => c.Id).Take(60), ct);
        return lista.Select(ADto).ToList();
    }

    public async Task<IReadOnlyList<GastoDto>> ListarGastosAsync(DateTime desde, DateTime hasta, ContextoUsuario quien, CancellationToken ct)
    {
        quien.Exigir(Permiso.Gastos);
        return await GastosAsync(desde, hasta, ct);
    }

    public async Task<GastoDto> RegistrarGastoAsync(GastoCmd cmd, ContextoUsuario quien, CancellationToken ct)
    {
        quien.Exigir(Permiso.Gastos);
        var g = new Gasto(cmd.Concepto, cmd.Monto, quien.Id, quien.NombreCompleto, _reloj.Ahora);
        _datos.Agregar(g);
        await _uow.GuardarCambiosAsync(ct);
        await _auditoria.RegistrarAsync(quien, "Gastos", "Registrar gasto", $"{g.Concepto}: C${g.Monto:N2}", null, NivelAuditoria.Info, ct);
        _eventos.Publicar("caja");
        return new GastoDto(g.Id, g.Fecha, g.Concepto, g.Monto, g.Usuario);
    }

    public async Task EliminarGastoAsync(int id, ContextoUsuario quien, CancellationToken ct)
    {
        quien.Exigir(Permiso.Gastos);
        var g = await _datos.PrimeroAsync(_datos.Consulta<Gasto>().Where(x => x.Id == id), ct) ?? throw new ErrorDeNegocio("Ese gasto no existe.");
        _datos.Quitar(g);
        await _uow.GuardarCambiosAsync(ct);
        await _auditoria.RegistrarAsync(quien, "Gastos", "Eliminar gasto", $"{g.Concepto}: C${g.Monto:N2}", $"Lo registró {g.Usuario} el {g.Fecha:dd/MM HH:mm}",
            NivelAuditoria.Advertencia, ct);
        _eventos.Publicar("caja");
    }

    private async Task<List<GastoDto>> GastosAsync(DateTime desde, DateTime hasta, CancellationToken ct)
    {
        var lista = await _datos.ListaAsync(_datos.Consulta<Gasto>().Where(g => g.Fecha >= desde && g.Fecha < hasta).OrderByDescending(g => g.Fecha), ct);
        return lista.Select(g => new GastoDto(g.Id, g.Fecha, g.Concepto, g.Monto, g.Usuario)).ToList();
    }

    private static CierreDto ADto(CierreCaja c) => new(c.Id, c.Fecha, c.Desde, c.Hasta, c.Usuario, c.FondoInicial, c.EfectivoCordobas,
        c.EfectivoDolares, c.Transferencias, c.Tarjetas, c.Gastos, c.AbonosMandados, c.Pendientes, c.TotalVendido, c.Facturas,
        c.EsperadoCordobas, c.EsperadoDolares, c.ContadoCordobas, c.ContadoDolares, c.TipoCambio, c.Diferencia, c.Nota);
}
