#nullable enable
using Cantones.Application;
using Cantones.Application.Documentos;
using Cantones.Application.Interfaces;
using Cantones.Application.Pagos;
using Cantones.Domain;
using Cantones.Domain.Entidades;
using Cantones.Domain.Servicios;
using Xunit;

namespace Cantones.Tests;

public class AgrupadorTests
{
    [Fact]
    public void Agrupa_tamanos_del_mismo_plato()
    {
        var productos = new[]
        {
            PedidoTests.Producto(1, "Arroz Cantones", 100m),
            PedidoTests.Producto(2, "Arroz Cantones de 150", 150m),
            PedidoTests.Producto(3, "Arroz Cantones de 200", 200m),
        };
        var grupo = Assert.Single(AgrupadorDeTamanos.Agrupar(productos));
        Assert.Equal("Arroz Cantones", grupo.Nombre);
        Assert.Equal(3, grupo.Opciones.Count);
    }

    [Theory]
    [InlineData("Combo de Alitas (6 pzs.)", "Combo de Alitas", "6 pzs.")]
    [InlineData("Arroz con Pollo de 300", "Arroz con Pollo", "300")]
    public void Separa_nombre_y_tamano(string nombre, string baseEsperada, string tamano)
    {
        var (b, t) = AgrupadorDeTamanos.Separar(nombre);
        Assert.Equal(baseEsperada, b);
        Assert.Equal(tamano, t);
    }
}

public class PagosTests
{
    private static readonly DatosNegocio Negocio = new() { TipoCambioDolar = 36.60m, Bancos = new() { "BAC - Córdobas" } };

    [Fact]
    public void Efectivo_calcula_el_vuelto()
    {
        var r = new PagoEfectivoCordobas().Procesar(530m, new SolicitudPago(MetodoPago.EfectivoCordobas, 600m, null, null, null), Negocio);
        Assert.Equal(70m, r.Cambio);
    }

    [Fact]
    public void Efectivo_insuficiente_se_rechaza()
    {
        Assert.Throws<ErrorDeNegocio>(() => new PagoEfectivoCordobas()
            .Procesar(530m, new SolicitudPago(MetodoPago.EfectivoCordobas, 500m, null, null, null), Negocio));
    }

    [Fact]
    public void Dolares_se_convierten_con_la_tasa_del_dia()
    {
        var r = new PagoEfectivoDolares().Procesar(300m, new SolicitudPago(MetodoPago.EfectivoDolares, null, 10m, null, null), Negocio);
        Assert.Equal(366m, r.MontoRecibido);
        Assert.Equal(66m, r.Cambio);
    }

    [Fact]
    public void Transferencia_exige_banco_conocido_y_referencia()
    {
        var pago = new PagoTransferencia();
        Assert.Throws<ErrorDeNegocio>(() => pago.Procesar(100m, new SolicitudPago(MetodoPago.Transferencia, null, null, "Otro", "12345"), Negocio));
        Assert.Throws<ErrorDeNegocio>(() => pago.Procesar(100m, new SolicitudPago(MetodoPago.Transferencia, null, null, "BAC - Córdobas", "12"), Negocio));
        Assert.Equal("BAC - Córdobas", pago.Procesar(100m, new SolicitudPago(MetodoPago.Transferencia, null, null, "BAC - Córdobas", "998877"), Negocio).Banco);
    }

    [Fact]
    public void La_fabrica_entrega_la_estrategia_de_cada_metodo()
    {
        var fabrica = new FabricaEstrategiasPago(new IEstrategiaPago[] { new PagoEfectivoCordobas(), new PagoTarjeta() });
        Assert.Equal(MetodoPago.Tarjeta, fabrica.Crear(MetodoPago.Tarjeta).Metodo);
        Assert.Throws<ErrorDeNegocio>(() => fabrica.Crear(MetodoPago.Transferencia));
    }
}

public class FacturaTests
{
    [Fact]
    public void La_factura_lleva_los_mismos_textos_del_ticket_anterior()
    {
        var ahora = new DateTime(2026, 12, 3, 17, 31, 0);
        var pedido = new Pedido(TipoOrden.ParaLlevar, 3, null, 1, "Karla López", ahora);
        pedido.AgregarProducto(PedidoTests.Producto(1, "Arroz Cantones de 150", 150m), 2, "", null);
        pedido.AsignarCliente("Don Ernesto", null);
        var pago = new ResultadoPago(MetodoPago.EfectivoCordobas, 400m, 100m, null, null, null, null);
        var factura = Factura.DesdePedido(pedido, pago, ahora);
        factura.FijarId(1);
        var negocio = new DatosNegocio { Ruc = "449-241294-0003G", DireccionLinea1 = "Puente la hielera 30 varas al sur Guanuca" };
        var textos = new FabricaDocumentos().CrearFactura(factura, negocio).Lineas.Select(l => l.Texto).ToList();
        Assert.Contains("Factura 00001", textos);
        Assert.Contains("RUC 449-241294-0003G", textos);
        Assert.Contains("Para llevar · Pedido 3", textos);
        Assert.Contains("Le atendió: Karla López", textos);
        Assert.Contains("Cambio", textos);
        Assert.Contains("CANT  DESCRIPCIÓN", textos);
        Assert.Contains("Que Dios te bendiga", textos);
    }
}

public class UsuarioTests
{
    [Fact]
    public void Cinco_intentos_fallidos_bloquean_cinco_minutos()
    {
        var ahora = new DateTime(2026, 12, 3, 8, 0, 0);
        var u = new Usuario("caja", "Karla", Rol.Cajero, "hash");
        for (var i = 0; i < Usuario.IntentosPermitidos; i++) u.RegistrarIntentoFallido(ahora);
        Assert.True(u.EstaBloqueado(ahora.AddMinutes(4)));
        Assert.False(u.EstaBloqueado(ahora.AddMinutes(6)));
    }

    [Fact]
    public void Vender_depende_del_permiso_y_no_del_rol()
    {
        var caja = new Usuario("caja", "Karla", Rol.Cajero, "h");
        Assert.True(caja.PuedeVender);
        caja.CambiarRolYPermisos(Rol.Cajero, Permiso.VerVentas);
        Assert.False(caja.PuedeVender);
    }
}
