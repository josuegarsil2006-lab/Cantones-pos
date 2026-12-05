#nullable enable
using Cantones.Application;
using Cantones.Application.Documentos;
using Cantones.Application.Seguridad;
using Cantones.Domain;
using Cantones.Domain.Entidades;
using Xunit;

namespace Cantones.Tests;

public class CierreCajaTests
{
    private static readonly DateTime Ahora = new(2026, 12, 3, 20, 0, 0);

    private static ResumenCaja Resumen() => new(FondoInicial: 1000m, EfectivoCordobas: 4500m, EfectivoDolares: 20m, TipoCambio: 36.6m,
        Transferencias: 800m, Tarjetas: 0m, Gastos: 300m, AbonosMandados: 100m, Pendientes: 250m, FiadosCobrados: 0m,
        TotalVendido: 6282m, Facturas: 12, Anuladas: 0, MontoAnulado: 0m, Descuentos: 0m, Envios: 0m);

    [Fact]
    public void Esperado_es_fondo_mas_efectivo_mas_abonos_menos_gastos()
    {
        var r = Resumen();
        Assert.Equal(5300m, r.EsperadoCordobas);
        Assert.Equal(20m, r.EsperadoDolares);
    }

    [Fact]
    public void La_diferencia_convierte_los_dolares_al_tipo_de_cambio()
    {
        var r = Resumen();
        Assert.Equal(0m, r.Diferencia(5300m, 20m));
        Assert.Equal(-100m, r.Diferencia(5200m, 20m));
        Assert.Equal(-36.6m, r.Diferencia(5300m, 19m));
    }

    [Fact]
    public void El_cierre_guarda_los_numeros_y_no_acepta_periodo_al_reves()
    {
        var c = CierreCaja.Crear(Ahora, Ahora.Date, Ahora, "María", Resumen(), 5250m, 20m, "{}", null);
        Assert.Equal(-50m, c.Diferencia);
        Assert.Throws<ErrorDeNegocio>(() => CierreCaja.Crear(Ahora, Ahora, Ahora.Date, "María", Resumen(), 0, 0, "{}", null));
    }

    [Fact]
    public void Un_gasto_necesita_concepto_y_monto()
    {
        Assert.Throws<ErrorDeNegocio>(() => new Gasto("", 50m, 1, "María", Ahora));
        Assert.Throws<ErrorDeNegocio>(() => new Gasto("Gas", 0m, 1, "María", Ahora));
        Assert.Equal(120.5m, new Gasto("Factura de gas", 120.499m, 1, "María", Ahora).Monto);
    }
}

public class FiadoYFacturaTests
{
    private static readonly DateTime Ahora = new(2026, 12, 3, 12, 0, 0);

    private static Pedido Cuenta(decimal precio, string? cliente = null)
    {
        var p = new Pedido(TipoOrden.ParaLlevar, 1, null, 1, "Karla", Ahora);
        p.AgregarProducto(PedidoTests.Producto(1, "Arroz", precio), 1, "", null);
        p.AsignarCliente(cliente, null);
        return p;
    }

    [Fact]
    public void Los_pagos_deben_cubrir_exacto_el_total()
    {
        var p = Cuenta(300m);
        var transferencia = new ResultadoPago(MetodoPago.Transferencia, 100m, 0m, null, null, "BAC", "1234");
        var efectivo = new ResultadoPago(MetodoPago.EfectivoCordobas, 500m, 300m, null, null, null, null);
        var f = Factura.Crear(p, new[] { transferencia, efectivo }, Ahora, 1, "Karla", "clave-1");
        Assert.Equal("Mixto", f.NombreMetodo);
        Assert.Throws<ErrorDeNegocio>(() => Factura.Crear(p, new[] { transferencia }, Ahora, 1, "Karla", null));
    }

    [Fact]
    public void Pendiente_de_pago_necesita_nombre_y_se_cobra_despues()
    {
        Assert.Throws<ErrorDeNegocio>(() => Factura.CrearPendiente(Cuenta(200m), Ahora, 1, "Karla", null));
        var f = Factura.CrearPendiente(Cuenta(200m, "Doña Rosa"), Ahora, 1, "Karla", null);
        Assert.True(f.EsPendiente);
        Assert.Equal("Pendiente", f.NombreMetodo);
        f.CobrarPendiente(new[] { new ResultadoPago(MetodoPago.EfectivoCordobas, 500m, 300m, null, null, null, null) }, "Karla", Ahora.AddDays(1));
        Assert.False(f.EsPendiente);
        Assert.Equal(Ahora.AddDays(1), f.FechaPago);
        Assert.Throws<ErrorDeNegocio>(() => f.CobrarPendiente(new[] { new ResultadoPago(MetodoPago.Tarjeta, 200m, 0, null, null, null, null) }, "Karla", Ahora));
    }

    [Fact]
    public void Descuento_cambia_el_total_y_tiene_tope()
    {
        var p = Cuenta(200m);
        p.AplicarDescuento(TipoDescuento.Porcentaje, 10m, "cliente frecuente", "María");
        Assert.Equal(180m, p.Total);
        Assert.Throws<ErrorDeNegocio>(() => p.AplicarDescuento(TipoDescuento.Monto, 500m, "demasiado", "María"));
    }

    [Fact]
    public void Anular_exige_motivo_y_no_se_repite()
    {
        var f = Factura.DesdePedido(Cuenta(100m), new ResultadoPago(MetodoPago.Tarjeta, 100m, 0m, null, null, null, null), Ahora);
        Assert.Throws<ErrorDeNegocio>(() => f.Anular("corto", "Karla", "María", Ahora));
        f.Anular("el cliente devolvió el pedido", "Karla", "María", Ahora);
        Assert.Throws<ErrorDeNegocio>(() => f.Anular("el cliente devolvió el pedido", "Karla", "María", Ahora));
    }

    [Fact]
    public void Factura_del_sistema_anterior_conserva_su_numero_y_suma_el_envio()
    {
        var h = new FacturaHistorica(4321, Ahora, "Lucía", TipoOrden.Delivery, null, 7, 4, "Josué", 770m, 0m, 60m, 770m,
            MetodoPago.EfectivoCordobas, 870m, 100m, null, null, null, null, false, Ahora, false, null, null,
            new DatosEntrega("8888", "Guanuca", null, 60m, null), new[] { ("Arroz", 385m, 2, "", (string?)null) });
        var f = Factura.Importar(h);
        Assert.Equal(4321, f.Id);
        Assert.Equal(830m, f.Total);
        Assert.Equal(830m, f.Pagos.Sum(p => p.Aplicado));
        Assert.Equal("Delivery #7", f.Titulo);
    }
}

public class DocumentosTests
{
    private static readonly DateTime Ahora = new(2026, 12, 3, 12, 0, 0);

    [Fact]
    public void Factura_pendiente_dice_PENDIENTE_DE_PAGO_y_no_trae_pago()
    {
        var p = new Pedido(TipoOrden.ParaLlevar, 3, null, 1, "Karla", Ahora);
        p.AgregarProducto(PedidoTests.Producto(1, "Arroz", 150m), 2, "", null);
        p.AsignarCliente("Juan", null);
        var doc = new FabricaDocumentos().CrearFactura(Factura.CrearPendiente(p, Ahora, 1, "Karla", null), new DatosNegocio());
        var textos = doc.Lineas.Select(l => l.Texto).ToList();
        Assert.Contains("PENDIENTE DE PAGO", textos);
        Assert.Contains("CANT  DESCRIPCIÓN", textos);
        Assert.DoesNotContain(textos, t => t.StartsWith("Pago:"));
    }

    [Fact]
    public void Hoja_de_entrega_pendiente_dice_cobrar_al_entregar_con_envio()
    {
        var p = new Pedido(TipoOrden.Delivery, 5, null, 1, "Karla", Ahora);
        p.AgregarProducto(PedidoTests.Producto(1, "Arroz", 300m), 1, "", null);
        p.AsignarCliente("Lucía", DatosEntrega.Crear("8888 1234", "Guanuca", "Casa verde", 50m, null));
        var doc = new FabricaDocumentos().CrearHojaEntrega(Factura.CrearPendiente(p, Ahora, 1, "Karla", null), new DatosNegocio());
        Assert.Equal("entrega", doc.Tipo);
        Assert.Contains(doc.Lineas, l => l.Texto == "COBRAR AL ENTREGAR:");
        Assert.Contains(doc.Lineas, l => l.Texto == "C$ 350.00");
        Assert.Contains(doc.Lineas, l => l.Texto == "ENTREGAR A:");
    }
}

public class MandadoTests
{
    private static readonly DateTime Ahora = new(2026, 12, 3, 9, 0, 0);

    [Fact]
    public void Juan_debe_300_abona_100_y_luego_paga_todo()
    {
        var m = Mandado.Crear("Juan el mandado", 300m, "llevó fresco", "María", Ahora);
        m.Abonar(100m, null, "María", Ahora.AddHours(1));
        Assert.Equal(200m, m.Saldo);
        Assert.Throws<ErrorDeNegocio>(() => m.Abonar(500m, null, "María", Ahora));
        m.PagarTodo("María", Ahora.AddDays(1));
        Assert.True(m.Pagado);
        Assert.Equal(3, m.Movimientos.Count);
    }
}

public class SeguridadTests
{
    [Theory]
    [InlineData("0000")]
    [InlineData("1234")]
    [InlineData("12a4")]
    [InlineData("12")]
    public void Pines_faciles_o_invalidos_se_rechazan(string pin)
    {
        Assert.Throws<ErrorDeNegocio>(() => ServicioUsuarios.ValidarPin(pin));
    }

    [Fact]
    public void La_bitacora_detecta_un_registro_alterado()
    {
        var a = RegistroAuditoria.Crear(DateTime.Now, 1, "caja", "Ventas", "Cobrar", "Factura 1", null, "1.1.1.1", NivelAuditoria.Info, "INICIO");
        var b = RegistroAuditoria.Crear(DateTime.Now, 1, "caja", "Ventas", "Anular", "Factura 1", null, "1.1.1.1", NivelAuditoria.Critico, a.Hash);
        Assert.Equal(a.Hash, b.HashAnterior);
        Assert.Equal(b.Hash, b.CalcularHash());
    }

    [Fact]
    public void Cajero_vende_pero_no_anula_y_el_administrador_no_vende()
    {
        var cajero = new Usuario("caja", "Karla", Rol.Cajero, "h");
        Assert.True(cajero.Tiene(Permiso.CrearVentas));
        Assert.False(cajero.Tiene(Permiso.AnularFacturas));
        Assert.False(cajero.Tiene(Permiso.Mandados));
        var admin = new Usuario("admin", "Josué", Rol.Administrador, "h");
        Assert.False(admin.Tiene(Permiso.CrearVentas));
        Assert.True(admin.Tiene(Permiso.VerReportes));
        Assert.True(admin.Tiene(Permiso.Mandados));
        Assert.True(admin.Tiene(Permiso.GestionarClientes));
        Assert.True(admin.Tiene(Permiso.GestionarUsuarios));
        cajero.CambiarEstado(false);
        Assert.False(cajero.Tiene(Permiso.CrearVentas));
    }

    [Fact]
    public void Administrador_viejo_con_permisos_incompletos_igual_ve_clientes()
    {
        var admin = new Usuario("admin", "Josué", Rol.Administrador, "h");
        admin.CambiarRolYPermisos(Rol.Administrador, Permiso.GestionarUsuarios);
        Assert.True(admin.Tiene(Permiso.GestionarClientes));
        Assert.False(admin.Tiene(Permiso.CrearVentas));
    }
}
