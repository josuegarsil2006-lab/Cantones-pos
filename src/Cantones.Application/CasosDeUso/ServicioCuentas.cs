#nullable enable
using Cantones.Application.Ajustes;
using Cantones.Application.Dtos;
using Cantones.Application.Interfaces;
using Cantones.Application.Seguridad;
using Cantones.Domain;
using Cantones.Domain.Entidades;

namespace Cantones.Application.CasosDeUso;

public sealed record DescuentoCmd(TipoDescuento Tipo, decimal Valor, string Motivo, AutorizacionCmd? Autorizacion);
public sealed record ForzarCantidadCmd(int Cantidad, string Motivo, AutorizacionCmd? Autorizacion);
public sealed record AnularPedidoCmd(string Motivo, AutorizacionCmd? Autorizacion);

/// <summary>
/// Operaciones delicadas de la cuenta. Solo dos piden PIN de gerente porque pueden esconder un robo:
/// quitar un plato que ya salió a cocina y cancelar una cuenta con platos en cocina.
/// El descuento no pide PIN, pero tiene tope, motivo obligatorio y queda en la bitácora.
/// </summary>
public sealed class ServicioCuentas
{
    private readonly IRepositorioPedidos _pedidos;
    private readonly IUnidadDeTrabajo _uow;
    private readonly IReloj _reloj;
    private readonly AlmacenAjustes _ajustes;
    private readonly ServicioAutorizaciones _autorizaciones;
    private readonly ServicioAuditoria _auditoria;
    private readonly IEventos _eventos;

    public ServicioCuentas(IRepositorioPedidos pedidos, IUnidadDeTrabajo uow, IReloj reloj, AlmacenAjustes ajustes,
        ServicioAutorizaciones autorizaciones, ServicioAuditoria auditoria, IEventos eventos)
    {
        _pedidos = pedidos;
        _uow = uow;
        _reloj = reloj;
        _ajustes = ajustes;
        _autorizaciones = autorizaciones;
        _auditoria = auditoria;
        _eventos = eventos;
    }

    public async Task<PedidoDto> DescuentoAsync(int id, DescuentoCmd cmd, ContextoUsuario quien, CancellationToken ct)
    {
        var v = _ajustes.Ventas;
        if (!v.PermitirDescuentos) throw new ErrorDeNegocio("Los descuentos están desactivados en Ajustes.");
        var pedido = await Buscar(id, ct);
        var porcentaje = cmd.Tipo == TipoDescuento.Porcentaje ? cmd.Valor : pedido.Subtotal == 0 ? 100 : cmd.Valor * 100 / pedido.Subtotal;
        if (porcentaje > v.DescuentoMaximoPorcentaje) throw new ErrorDeNegocio($"El descuento máximo permitido es {v.DescuentoMaximoPorcentaje:0}%.");
        quien.Exigir(Permiso.AplicarDescuentos);
        var autorizo = quien.NombreCompleto;
        pedido.AplicarDescuento(cmd.Tipo, cmd.Valor, cmd.Motivo, autorizo);
        await _uow.GuardarCambiosAsync(ct);
        await _auditoria.RegistrarAsync(quien, "Ventas", "Descuento",
            $"Descuento de C${pedido.MontoDescuento:0.00} ({pedido.PorcentajeDescuento:0.#}%) en {pedido.Titulo}",
            $"Motivo: {cmd.Motivo} · Autorizó: {autorizo}", NivelAuditoria.Advertencia, ct);
        return Publicar(pedido);
    }

    public async Task<PedidoDto> QuitarDescuentoAsync(int id, ContextoUsuario quien, CancellationToken ct)
    {
        quien.Exigir(Permiso.AplicarDescuentos);
        var pedido = await Buscar(id, ct);
        pedido.QuitarDescuento();
        await _uow.GuardarCambiosAsync(ct);
        await _auditoria.RegistrarAsync(quien, "Ventas", "Quitar descuento", $"Quitó el descuento de {pedido.Titulo}", null, NivelAuditoria.Info, ct);
        return Publicar(pedido);
    }

    /// <summary>Bajar o quitar un plato que ya salió a cocina: el robo más común; siempre con autorización.</summary>
    public async Task<PedidoDto> ForzarCantidadAsync(int id, int itemId, ForzarCantidadCmd cmd, ContextoUsuario quien, CancellationToken ct)
    {
        if ((cmd.Motivo ?? "").Trim().Length < 5) throw new ErrorDeNegocio("Escribí el motivo.");
        var pedido = await Buscar(id, ct);
        var item = pedido.Items.FirstOrDefault(i => i.Id == itemId) ?? throw new ErrorDeNegocio("Ese plato ya no está en la cuenta.");
        var autorizo = await _autorizaciones.ExigirAsync(quien, Permiso.ModificarPedidosEnviados, cmd.Autorizacion, "quitar un plato que ya está en cocina", ct);
        var antes = item.Cantidad;
        var nombre = item.Nombre;
        pedido.ForzarCantidad(itemId, cmd.Cantidad);
        await _uow.GuardarCambiosAsync(ct);
        await _auditoria.RegistrarAsync(quien, "Ventas", "Quitar plato enviado", $"{nombre}: {antes} → {Math.Max(0, cmd.Cantidad)} en {pedido.Titulo}",
            $"Motivo: {cmd.Motivo} · Autorizó: {autorizo}", NivelAuditoria.Critico, ct);
        return Publicar(pedido);
    }

    public async Task AnularAsync(int id, AnularPedidoCmd cmd, ContextoUsuario quien, CancellationToken ct)
    {
        var pedido = await Buscar(id, ct);
        var conCocina = pedido.TienePlatosEnCocina;
        var autorizo = conCocina
            ? await _autorizaciones.ExigirAsync(quien, Permiso.ModificarPedidosEnviados, cmd.Autorizacion, "cancelar una cuenta con platos en cocina", ct)
            : quien.NombreCompleto;
        if (!conCocina) quien.Exigir(Permiso.CrearVentas);
        var total = pedido.Total;
        if (pedido.Items.Count == 0) pedido.Cancelar(); else pedido.Anular(cmd.Motivo);
        await _uow.GuardarCambiosAsync(ct);
        if (total > 0)
            await _auditoria.RegistrarAsync(quien, "Ventas", "Cancelar cuenta", $"Canceló {pedido.Titulo} por C${total:0.00}",
                $"Motivo: {cmd.Motivo} · Autorizó: {autorizo}", conCocina ? NivelAuditoria.Critico : NivelAuditoria.Advertencia, ct);
        _eventos.Publicar("pedidos");
    }

    private PedidoDto Publicar(Pedido p)
    {
        _eventos.Publicar("pedidos");
        return Mapeador.APedido(p, _reloj.Ahora);
    }

    private async Task<Pedido> Buscar(int id, CancellationToken ct) =>
        await _pedidos.ObtenerAsync(id, ct) ?? throw new ErrorDeNegocio("Esa cuenta ya no existe.");
}
