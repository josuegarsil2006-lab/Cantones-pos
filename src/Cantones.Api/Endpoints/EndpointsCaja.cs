#nullable enable
using Cantones.Api.Seguridad;
using Cantones.Application.Ajustes;
using Cantones.Application.CasosDeUso;
using Cantones.Application.Dtos;
using Cantones.Domain;

namespace Cantones.Api.Endpoints;

public sealed record CantidadCmd(int Cantidad);

/// <summary>Todo lo que usa la caja: menú, cuentas, cocina, delivery y cobro.</summary>
public static class EndpointsCaja
{
    public static void Mapear(WebApplication app)
    {
        var g = app.MapGroup("/api").RequireAuthorization();
        g.MapGet("/negocio", (AlmacenAjustes a) => Results.Ok(NegocioParaCaja(a))).RequiereAlguno(Permiso.CrearVentas, Permiso.VerVentas);
        g.MapGet("/menu", (ServicioMenu s, CancellationToken ct) => s.ObtenerAsync(ct)).RequiereAlguno(Permiso.CrearVentas, Permiso.VerVentas);
        g.MapGet("/mesas", (ServicioPedidos s, CancellationToken ct) => s.MapaDeMesasAsync(ct)).RequiereAlguno(Permiso.CrearVentas, Permiso.VerVentas);
        MapearPedidos(g.MapGroup("/pedidos").RequiereAlguno(Permiso.CrearVentas, Permiso.VerVentas));
        MapearCuentas(g.MapGroup("/pedidos/{id:int}"));
        MapearCocina(g);
    }

    private static object NegocioParaCaja(AlmacenAjustes a) => new
    {
        nombre = a.Negocio.NombreComercial, tipoCambioDolar = a.Moneda.TipoCambioDolar, bancos = a.Moneda.Bancos, aceptarDolares = a.Moneda.AceptarDolares,
        permitirPagosMixtos = a.Ventas.PermitirPagosMixtos, permitirDescuentos = a.Ventas.PermitirDescuentos,
        descuentoMaximo = a.Ventas.DescuentoMaximoPorcentaje, permitirFiado = a.Ventas.PermitirFiado,
        tarifaDelivery = a.Delivery.TarifaEnvio, repartidores = a.Delivery.Repartidores, imprimirFactura = a.Factura.ImprimirAlCobrar,
        imprimirComanda = a.Factura.ImprimirComandaAlEnviar, hojaEntrega = a.Factura.HojaDeEntregaEnDelivery,
        minutosAlerta = a.Ventas.MinutosAlertaCuentaAbierta, cuadritosLlevar = a.Ventas.CuadritosParaLlevar,
        cuadritosDelivery = a.Ventas.CuadritosDelivery, mostrarCajero = a.Factura.MostrarCajero,
    };

    private static void MapearPedidos(RouteGroupBuilder g)
    {
        g.MapGet("", (ServicioPedidos s, CancellationToken ct) => s.ListarAbiertosAsync(ct));
        g.MapGet("/{id:int}", (int id, ServicioPedidos s, CancellationToken ct) => s.ObtenerAsync(id, ct));
        g.MapPost("", (AbrirPedidoCmd cmd, ServicioPedidos s, HttpContext ctx, CancellationToken ct) => s.AbrirAsync(cmd, ctx.Contexto(), ct));
        g.MapPost("/{id:int}/items", (int id, AgregarItemCmd cmd, ServicioPedidos s, CancellationToken ct) => s.AgregarItemAsync(id, cmd, ct))
            .Requiere(Permiso.CrearVentas);
        g.MapPut("/{id:int}/items/{itemId:int}", (int id, int itemId, CantidadCmd cmd, ServicioPedidos s, HttpContext ctx, CancellationToken ct) =>
            s.CambiarCantidadAsync(id, itemId, cmd.Cantidad, ctx.Contexto(), ct)).Requiere(Permiso.CrearVentas);
        g.MapPut("/{id:int}/items/{itemId:int}/nota", (int id, int itemId, NotaItemCmd cmd, ServicioPedidos s, CancellationToken ct) =>
            s.CambiarNotaAsync(id, itemId, cmd, ct)).Requiere(Permiso.CrearVentas);
        g.MapPut("/{id:int}/cliente", (int id, ClienteCmd cmd, ServicioPedidos s, CancellationToken ct) => s.AsignarClienteAsync(id, cmd, ct))
            .Requiere(Permiso.CrearVentas);
        g.MapGet("/{id:int}/prefactura", (int id, ServicioPedidos s, CancellationToken ct) => s.PrefacturaAsync(id, ct)).Requiere(Permiso.CrearVentas);
        g.MapPost("/{id:int}/cocina", (int id, ServicioPedidos s, HttpContext ctx, CancellationToken ct) => s.MandarACocinaAsync(id, ctx.Contexto(), ct)).Requiere(Permiso.CrearVentas);
        g.MapPost("/{id:int}/cobrar", (int id, CobroCmd cmd, ServicioCobro s, HttpContext ctx, CancellationToken ct) =>
            s.CobrarAsync(id, cmd, ctx.Contexto(), ct));
    }

    private static void MapearCuentas(RouteGroupBuilder g)
    {
        g.MapPost("/descuento", (int id, DescuentoCmd cmd, ServicioCuentas s, HttpContext ctx, CancellationToken ct) => s.DescuentoAsync(id, cmd, ctx.Contexto(), ct));
        g.MapDelete("/descuento", (int id, ServicioCuentas s, HttpContext ctx, CancellationToken ct) => s.QuitarDescuentoAsync(id, ctx.Contexto(), ct));
        g.MapPost("/items/{itemId:int}/forzar", (int id, int itemId, ForzarCantidadCmd cmd, ServicioCuentas s, HttpContext ctx, CancellationToken ct) =>
            s.ForzarCantidadAsync(id, itemId, cmd, ctx.Contexto(), ct));
        g.MapPost("/anular", async (int id, AnularPedidoCmd cmd, ServicioCuentas s, HttpContext ctx, CancellationToken ct) =>
        {
            await s.AnularAsync(id, cmd, ctx.Contexto(), ct);
            return Results.NoContent();
        });
    }

    private static void MapearCocina(RouteGroupBuilder g)
    {
        g.MapGet("/cocina", (ServicioCocina s, CancellationToken ct) => s.EnPreparacionAsync(ct)).RequiereAlguno(Permiso.PantallaCocina, Permiso.CrearVentas);
        g.MapPost("/cocina/{id:int}/listo", async (int id, ServicioCocina s, CancellationToken ct) =>
        {
            await s.MarcarListoAsync(id, ct);
            return Results.NoContent();
        }).RequiereAlguno(Permiso.PantallaCocina, Permiso.CrearVentas);
    }
}
