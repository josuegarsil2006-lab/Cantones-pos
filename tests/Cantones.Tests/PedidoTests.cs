#nullable enable
using Cantones.Domain;
using Cantones.Domain.Entidades;
using Xunit;

namespace Cantones.Tests;

public class PedidoTests
{
    private static readonly DateTime Ahora = new(2026, 12, 3, 12, 0, 0);

    internal static Producto Producto(int id, string nombre, decimal precio)
    {
        var p = new Producto(nombre, precio, "Especialidad en Arroz");
        p.FijarId(id);
        return p;
    }

    private static Pedido ParaLlevar() => new(TipoOrden.ParaLlevar, 3, null, 1, "Karla", Ahora);

    [Fact]
    public void Agregar_el_mismo_plato_suma_cantidad_en_la_misma_linea()
    {
        var pedido = ParaLlevar();
        var arroz = Producto(1, "Arroz Cantones de 150", 150m);
        pedido.AgregarProducto(arroz, 1, "", null);
        pedido.AgregarProducto(arroz, 2, "", null);
        Assert.Single(pedido.Items);
        Assert.Equal(3, pedido.Items[0].Cantidad);
        Assert.Equal(450m, pedido.Total);
    }

    [Fact]
    public void Mesa_sin_numero_no_se_puede_abrir()
    {
        Assert.Throws<ErrorDeNegocio>(() => new Pedido(TipoOrden.Mesa, 1, null, 1, "Karla", Ahora));
    }

    [Fact]
    public void Comanda_solo_lleva_lo_nuevo()
    {
        var pedido = ParaLlevar();
        pedido.AgregarProducto(Producto(1, "Arroz Cantones", 100m), 1, "", null);
        pedido.EnviarACocina(Ahora);
        pedido.AgregarProducto(Producto(2, "Gaseosa", 30m), 1, "", null);
        var nuevos = pedido.EnviarACocina(Ahora.AddMinutes(5));
        Assert.Single(nuevos);
        Assert.Equal("Gaseosa", nuevos[0].Nombre);
        Assert.Throws<ErrorDeNegocio>(() => pedido.EnviarACocina(Ahora));
    }

    [Fact]
    public void No_se_cancela_una_cuenta_con_platos_en_cocina()
    {
        var pedido = ParaLlevar();
        pedido.AgregarProducto(Producto(1, "Arroz Cantones", 100m), 1, "", null);
        pedido.EnviarACocina(Ahora);
        Assert.Throws<ErrorDeNegocio>(() => pedido.Cancelar());
    }

    [Fact]
    public void Delivery_suma_envio_y_exige_datos_para_cobrar()
    {
        var pedido = new Pedido(TipoOrden.Delivery, 1, null, 1, "Karla", Ahora);
        pedido.AgregarProducto(Producto(1, "Arroz Cantones", 100m), 1, "", null);
        Assert.Throws<ErrorDeNegocio>(() => pedido.MarcarCobrado());
        pedido.AsignarCliente("Lucía", DatosEntrega.Crear("8888 1234", "Guanuca", null, 40m, null));
        Assert.Equal(140m, pedido.Total);
        pedido.MarcarCobrado();
        Assert.Equal(EstadoPedido.Cobrado, pedido.Estado);
    }

    [Fact]
    public void Cuenta_vacia_no_se_cobra()
    {
        Assert.Throws<ErrorDeNegocio>(() => ParaLlevar().MarcarCobrado());
    }
}
