#nullable enable
using Cantones.Application.Administracion;
using Cantones.Application.Ajustes;
using Cantones.Application.Interfaces;
using Cantones.Application.Seguridad;
using Cantones.Domain;
using Cantones.Domain.Entidades;

namespace Cantones.Application.Panel;

public sealed record Kpi(string Clave, string Titulo, decimal Valor, decimal? Anterior, string Formato, string? Detalle);
public sealed record PuntoSerie(string Etiqueta, decimal Valor, decimal? Comparacion);
public sealed record Porcion(string Etiqueta, decimal Valor);
public sealed record Alerta(string Nivel, string Titulo, string Detalle, string? Ir);
public sealed record ActividadReciente(DateTime Fecha, string Usuario, string Accion, string Descripcion, NivelAuditoria Nivel);

public sealed record PanelInicioDto(DateTime Generado, IReadOnlyList<Kpi> Kpis, IReadOnlyList<PuntoSerie> VentasPorHora,
    IReadOnlyList<PuntoSerie> Ultimos7Dias, IReadOnlyList<Porcion> MetodosPago, IReadOnlyList<Porcion> TiposOrden,
    IReadOnlyList<Porcion> TopProductos, IReadOnlyList<string> Resumen, IReadOnlyList<Alerta> Alertas,
    IReadOnlyList<ActividadReciente> Actividad, IReadOnlyList<ProductoVendido> MasVendidos, decimal EfectivoHoy, decimal FiadoPendiente, int Fiados);

/// <summary>Panel de inicio y "en vivo" del gerente: números reales de las facturas, sin inventar nada.</summary>
public sealed class ServicioInicio
{
    private readonly IDatos _datos;
    private readonly IReloj _reloj;
    private readonly AlmacenAjustes _ajustes;

    public ServicioInicio(IDatos datos, IReloj reloj, AlmacenAjustes ajustes)
    {
        _datos = datos;
        _reloj = reloj;
        _ajustes = ajustes;
    }

    public async Task<PanelInicioDto> ObtenerAsync(ContextoUsuario quien, CancellationToken ct)
    {
        if (!quien.Tiene(Permiso.VerReportes)) quien.Exigir(Permiso.VerPanelEnVivo);
        var hoy = _reloj.Ahora.Date;
        var inicioMes = new DateTime(hoy.Year, hoy.Month, 1);
        var desde = new[] { inicioMes.AddMonths(-1), hoy.AddDays(-14) }.Min();
        var facturas = await _datos.ListaAsync(_datos.Consulta<Factura>().Where(f => f.Fecha >= desde), ct);
        var abiertos = await _datos.ListaAsync(_datos.Consulta<Pedido>().Where(p => p.Estado == EstadoPedido.Abierto), ct);
        var actividad = await _datos.ListaAsync(_datos.Consulta<RegistroAuditoria>().Where(r => r.Nivel != NivelAuditoria.Info || r.Accion == "Cobrar")
            .OrderByDescending(r => r.Id).Take(12), ct);
        var vig = facturas.Where(f => !f.Anulada).ToList();
        var fiados = await _datos.ListaAsync(_datos.Consulta<Factura>().Where(f => !f.Anulada && f.EstadoPago == EstadoPago.Pendiente), ct);
        var deHoy = vig.Where(f => f.Fecha >= hoy).ToList();
        return new PanelInicioDto(_reloj.Ahora, Kpis(vig, facturas, abiertos, hoy, inicioMes), PorHora(vig, hoy), Semana(vig, hoy),
            Metodos(deHoy), Tipos(deHoy), Top(deHoy), Resumen(vig, facturas, hoy), Alertas(abiertos, facturas, hoy),
            actividad.Select(r => new ActividadReciente(r.Fecha, r.Usuario, r.Accion, r.Descripcion, r.Nivel)).ToList(),
            MasVendidos(deHoy), Efectivo(vig, hoy), fiados.Sum(f => f.Venta), fiados.Count);
    }

    private static decimal Suma(IEnumerable<Factura> f, DateTime desde, DateTime hasta) => f.Where(x => x.Fecha >= desde && x.Fecha < hasta).Sum(x => x.Venta);

    private List<Kpi> Kpis(List<Factura> vig, List<Factura> todas, List<Pedido> abiertos, DateTime hoy, DateTime mes)
    {
        var lunes = hoy.AddDays(-(((int)hoy.DayOfWeek + 6) % 7));
        var deHoy = vig.Where(f => f.Fecha >= hoy).ToList();
        var ayer = vig.Where(f => f.Fecha >= hoy.AddDays(-1) && f.Fecha < hoy).ToList();
        var ayerMismaHora = Suma(vig, hoy.AddDays(-1), hoy.AddDays(-1) + _reloj.Ahora.TimeOfDay);
        var promedio = deHoy.Count == 0 ? 0 : deHoy.Average(f => f.Venta);
        var promAyer = ayer.Count == 0 ? (decimal?)null : ayer.Average(f => f.Venta);
        var anuladasHoy = todas.Where(f => f.Anulada && f.Fecha >= hoy).ToList();
        return new List<Kpi>
        {
            new("hoy", "Ventas de hoy", deHoy.Sum(f => f.Venta), Suma(vig, hoy.AddDays(-1), hoy), "dinero", $"{deHoy.Count} facturas"),
            new("ayer", "Ayer", ayer.Sum(f => f.Venta), null, "dinero", $"{ayer.Count} facturas"),
            new("semana", "Esta semana", Suma(vig, lunes, hoy.AddDays(1)), Suma(vig, lunes.AddDays(-7), hoy.AddDays(-6)), "dinero", "vs. semana pasada a la fecha"),
            new("mes", "Este mes", Suma(vig, mes, hoy.AddDays(1)), Suma(vig, mes.AddMonths(-1), mes.AddMonths(-1).AddDays(hoy.Day)), "dinero", "vs. mes pasado a la fecha"),
            new("ticket", "Ticket promedio", Dinero.Redondear(promedio), promAyer is null ? null : Dinero.Redondear(promAyer.Value), "dinero", "por factura hoy"),
            new("clientes", "Clientes atendidos", deHoy.Count, ayer.Count, "numero", "facturas de hoy"),
            new("abiertas", "Cuentas abiertas", abiertos.Count, null, "numero", $"C${abiertos.Sum(p => p.Total):N2} por cobrar"),
            new("descuentos", "Descuentos hoy", deHoy.Sum(f => f.Descuento), null, "dinero", $"{deHoy.Count(f => f.Descuento > 0)} facturas"),
            new("anuladas", "Anuladas hoy", anuladasHoy.Sum(f => f.Venta), null, "dinero", $"{anuladasHoy.Count} facturas"),
        };
    }

    private static List<PuntoSerie> PorHora(List<Factura> vig, DateTime hoy)
    {
        var horas = Enumerable.Range(9, 14).ToList();
        return horas.Select(h => new PuntoSerie(h <= 12 ? $"{h}{(h == 12 ? "p" : "a")}" : $"{h - 12}p",
            vig.Where(f => f.Fecha >= hoy && f.Fecha.Hour == h).Sum(f => f.Venta),
            vig.Where(f => f.Fecha >= hoy.AddDays(-7) && f.Fecha < hoy.AddDays(-6) && f.Fecha.Hour == h).Sum(f => f.Venta))).ToList();
    }

    private static List<PuntoSerie> Semana(List<Factura> vig, DateTime hoy)
    {
        var dias = new[] { "Dom", "Lun", "Mar", "Mié", "Jue", "Vie", "Sáb" };
        return Enumerable.Range(0, 7).Select(i => hoy.AddDays(i - 6)).Select(d => new PuntoSerie(dias[(int)d.DayOfWeek] + " " + d.Day,
            Suma(vig, d, d.AddDays(1)), Suma(vig, d.AddDays(-7), d.AddDays(-6)))).ToList();
    }

    /// <summary>Cómo pagaron lo vendido hoy. Lo fiado sale como su propia porción para que el pastel sume igual que las ventas.</summary>
    public static List<Porcion> Metodos(IReadOnlyList<Factura> facturas)
    {
        var porciones = facturas.Where(f => !f.EsPendiente).SelectMany(f => f.PagosSinEnvio()).GroupBy(p => p.Nombre)
            .Select(g => new Porcion(g.Key, g.Sum(p => p.Valor))).Where(p => p.Valor > 0).ToList();
        var fiado = facturas.Where(f => f.EsPendiente).Sum(f => f.Venta);
        if (fiado > 0) porciones.Add(new Porcion("Pendiente (fiado)", fiado));
        return porciones.OrderByDescending(p => p.Valor).ToList();
    }

    public static List<Porcion> Tipos(IReadOnlyList<Factura> hoy) => hoy.GroupBy(f => f.Tipo switch
    {
        TipoOrden.Mesa => "Mesa", TipoOrden.ParaLlevar => "Para llevar", TipoOrden.Delivery => "Delivery", _ => "Venta rápida",
    }).Select(g => new Porcion(g.Key, g.Sum(f => f.Venta))).OrderByDescending(p => p.Valor).ToList();

    public static List<Porcion> Top(IReadOnlyList<Factura> hoy) => hoy.SelectMany(f => f.Items).GroupBy(i => i.Nombre)
        .Select(g => new Porcion(g.Key, g.Sum(i => i.Subtotal))).OrderByDescending(p => p.Valor).Take(8).ToList();

    private static List<ProductoVendido> MasVendidos(List<Factura> hoy) => hoy.SelectMany(f => f.Items).GroupBy(i => i.Nombre)
        .Select(g => new ProductoVendido(g.Key, g.Sum(i => i.Cantidad), g.Sum(i => i.Subtotal))).OrderByDescending(p => p.Monto).Take(8).ToList();

    /// <summary>Efectivo cobrado hoy (en córdobas, los dólares convertidos), sin fondo ni gastos.</summary>
    private static decimal Efectivo(List<Factura> vig, DateTime hoy) => vig.Where(f => f.FechaPago >= hoy).SelectMany(f => f.PagosSinEnvio())
        .Where(p => p.Metodo is MetodoPago.EfectivoCordobas or MetodoPago.EfectivoDolares).Sum(p => p.Valor);

    /// <summary>Resumen escrito con reglas fijas sobre los números reales (no es inteligencia artificial).</summary>
    private List<string> Resumen(List<Factura> vig, List<Factura> todas, DateTime hoy)
    {
        var r = new List<string>();
        var deHoy = vig.Where(f => f.Fecha >= hoy).ToList();
        if (deHoy.Count == 0) { r.Add("Todavía no hay ventas hoy."); return r; }
        var ahora = _reloj.Ahora.TimeOfDay;
        var ayer = vig.Where(f => f.Fecha >= hoy.AddDays(-1) && f.Fecha < hoy.AddDays(-1) + ahora).Sum(f => f.Venta);
        var total = deHoy.Sum(f => f.Venta);
        if (ayer > 0)
        {
            var cambio = Math.Round((total - ayer) * 100 / ayer);
            r.Add(cambio >= 0 ? $"Las ventas van {cambio}% arriba de ayer a esta misma hora." : $"Las ventas van {-cambio}% abajo de ayer a esta misma hora.");
        }
        var top = deHoy.SelectMany(f => f.Items).GroupBy(i => i.Nombre).OrderByDescending(g => g.Sum(i => i.Cantidad)).FirstOrDefault();
        if (top is not null) r.Add($"El plato más vendido es {top.Key} ({top.Sum(i => i.Cantidad)} unidades).");
        var pico = deHoy.GroupBy(f => f.Fecha.Hour).OrderByDescending(g => g.Sum(f => f.Venta)).First().Key;
        r.Add($"La hora de más venta fue de {Hora(pico)} a {Hora(pico + 1)}");
        var desc = deHoy.Sum(f => f.Descuento);
        if (desc > 0) r.Add($"Se dieron C${desc:N2} en descuentos ({Math.Round(desc * 100 / (total + desc), 1)}% de lo vendido).");
        var anuladas = todas.Count(f => f.Anulada && f.Fecha >= hoy);
        if (anuladas > 0) r.Add($"Hay {anuladas} factura(s) anulada(s) hoy: revisalas en Facturas.");
        return r;
    }

    private static string Hora(int h) => h == 12 ? "12:00 p. m." : h > 12 ? $"{h - 12}:00 p. m." : $"{h}:00 a. m.";

    private List<Alerta> Alertas(List<Pedido> abiertos, List<Factura> todas, DateTime hoy)
    {
        var a = new List<Alerta>();
        var limite = _ajustes.Ventas.MinutosAlertaCuentaAbierta;
        foreach (var p in abiertos.Where(p => (_reloj.Ahora - p.AbiertoEn).TotalMinutes > limite && p.Items.Count > 0).Take(5))
            a.Add(new Alerta("advertencia", $"{p.Titulo} lleva {(int)(_reloj.Ahora - p.AbiertoEn).TotalMinutes} min abierta", $"C${p.Total:N2} sin cobrar", "mesas"));
        foreach (var f in todas.Where(f => f.Anulada && f.FechaAnulacion >= hoy).Take(5))
            a.Add(new Alerta("critico", $"Factura {f.Id:00000} anulada", $"{f.MotivoAnulacion} · autorizó {f.AnulacionAutorizadaPor}", "facturas"));
        return a;
    }
}
