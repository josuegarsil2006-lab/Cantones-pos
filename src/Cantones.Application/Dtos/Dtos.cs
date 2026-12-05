#nullable enable
using Cantones.Domain;
using Cantones.Domain.Entidades;
using Cantones.Domain.Servicios;

namespace Cantones.Application.Dtos;

/// <summary>El menú: cada producto por separado (Arroz de 100, Arroz de 200…) como en el sistema anterior.</summary>
public sealed record MenuDto(IReadOnlyList<string> Categorias, IReadOnlyList<GrupoProducto> Grupos,
    IReadOnlyList<ProductoMenuDto>? Productos = null, IReadOnlyList<int>? MasVendidos = null);

public sealed record ProductoMenuDto(int Id, string Nombre, decimal Precio, string Categoria, string? FotoRuta,
    IReadOnlyList<string> Modificadores, bool EsOferta, string? DescripcionOferta);

public sealed record ItemDto(int Id, int? ProductoId, string Nombre, decimal PrecioUnitario, int Cantidad,
    string Modificadores, string? Nota, int CantidadEnviada, decimal Subtotal);

public sealed record PedidoDto(int Id, TipoOrden Tipo, string Titulo, int Numero, int? NumeroMesa, string? NombreCliente,
    string NombreEmpleado, DateTime AbiertoEn, int MinutosAbierto, EstadoCocina EstadoCocina, int? MinutosEnCocina,
    DatosEntrega? Entrega, IReadOnlyList<ItemDto> Items,
    decimal Subtotal, decimal CostoEnvio, decimal Total, bool TienePendientesDeCocina,
    decimal MontoDescuento = 0, TipoDescuento? TipoDescuento = null, decimal ValorDescuento = 0, string? MotivoDescuento = null,
    bool Pagado = false);

public sealed record MesaDto(int Numero, int Sillas, int? PedidoId, string? NombreCliente, decimal Total,
    int Platos, int? MinutosAbierto, EstadoCocina? EstadoCocina);

public sealed record FacturaResumenDto(int Id, DateTime Fecha, string Titulo, string? Cliente, string Metodo,
    decimal Total, string Empleado, bool Anulada = false, string? CobradoPor = null, decimal Descuento = 0, int Reimpresiones = 0,
    TipoOrden Tipo = TipoOrden.ParaLlevar, bool Pendiente = false, DateTime? FechaPago = null);

public sealed record CobroDto(int FacturaId, decimal Total, decimal MontoRecibido, decimal Cambio, string Metodo);

public sealed record UsuarioSesion(int Id, string NombreUsuario, string NombreCompleto, Rol Rol);

public sealed record AbrirPedidoCmd(TipoOrden Tipo, int? NumeroMesa, string? NombreCliente);

public sealed record AgregarItemCmd(int ProductoId, int Cantidad, string? Modificadores, string? Nota);

public sealed record NotaItemCmd(string? Modificadores, string? Nota);

public sealed record ClienteCmd(string? NombreCliente, string? Telefono, string? Direccion, string? Referencia,
    decimal CostoEnvio, string? Repartidor);

public sealed record UsuarioInicialCmd(string NombreUsuario, string NombreCompleto, string Contrasena, string? Pin = null);

public sealed record ConfiguracionInicialCmd(UsuarioInicialCmd Administrador, UsuarioInicialCmd Gerente, UsuarioInicialCmd Cajero);

internal static class Mapeador
{
    public static PedidoDto APedido(Pedido p, DateTime ahora) => new(
        p.Id, p.Tipo, p.Titulo, p.Numero, p.NumeroMesa, p.NombreCliente, p.NombreEmpleado, p.AbiertoEn,
        Minutos(p.AbiertoEn, ahora), p.EstadoCocina,
        p.EnviadoCocinaEn is null ? null : Minutos(p.EnviadoCocinaEn.Value, p.ListoEn ?? ahora),
        p.Entrega, p.Items.Select(AItem).ToList(), p.Subtotal, p.CostoEnvio, p.Total,
        p.TienePendientesDeCocina, p.MontoDescuento, p.TipoDescuento, p.ValorDescuento, p.MotivoDescuento,
        p.Estado == EstadoPedido.Cobrado);

    public static ItemDto AItem(PedidoItem i) => new(i.Id, i.ProductoId, i.Nombre, i.PrecioUnitario, i.Cantidad,
        i.Modificadores, i.Nota, i.CantidadEnviada, i.Subtotal);

    public static FacturaResumenDto AResumen(Factura f) => new(f.Id, f.Fecha, f.Titulo, f.NombreCliente,
        f.NombreMetodo, f.Total, f.NombreEmpleado, f.Anulada, f.CobradoPor, f.Descuento, f.Reimpresiones, f.Tipo,
        f.EsPendiente, f.FechaPago);

    public static int Minutos(DateTime desde, DateTime hasta) => Math.Max(0, (int)(hasta - desde).TotalMinutes);
}
