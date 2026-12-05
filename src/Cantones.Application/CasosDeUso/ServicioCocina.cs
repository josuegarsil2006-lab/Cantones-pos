#nullable enable
using Cantones.Application.Dtos;
using Cantones.Application.Interfaces;
using Cantones.Domain;
using Cantones.Domain.Entidades;

namespace Cantones.Application.CasosDeUso;

public sealed class ServicioCocina
{
    private readonly IRepositorioPedidos _pedidos;
    private readonly IUnidadDeTrabajo _uow;
    private readonly IReloj _reloj;
    private readonly IDatos _datos;
    private readonly IEventos _eventos;

    public ServicioCocina(IRepositorioPedidos pedidos, IUnidadDeTrabajo uow, IReloj reloj, IDatos datos, IEventos eventos)
    {
        _pedidos = pedidos;
        _uow = uow;
        _reloj = reloj;
        _datos = datos;
        _eventos = eventos;
    }

    /// <summary>Comandas en cocina aunque ya estén pagadas (para llevar se paga antes) y las listas de los últimos 15 min.</summary>
    public async Task<IReadOnlyList<PedidoDto>> EnPreparacionAsync(CancellationToken ct)
    {
        var hace = _reloj.Ahora.AddMinutes(-15);
        var lista = await _datos.ListaAsync(_datos.Consulta<Pedido>().Where(p =>
            (p.Estado == EstadoPedido.Abierto || p.Estado == EstadoPedido.Cobrado) &&
            (p.EstadoCocina == EstadoCocina.EnCocina || (p.EstadoCocina == EstadoCocina.Listo && p.ListoEn >= hace))), ct);
        return lista.OrderBy(p => p.EstadoCocina).ThenBy(p => p.EnviadoCocinaEn)
            .Select(p => Mapeador.APedido(p, _reloj.Ahora)).ToList();
    }

    public async Task MarcarListoAsync(int pedidoId, CancellationToken ct)
    {
        var pedido = await _pedidos.ObtenerAsync(pedidoId, ct) ?? throw new ErrorDeNegocio("Ese pedido ya no existe.");
        pedido.MarcarListoEnCocina(_reloj.Ahora);
        await _uow.GuardarCambiosAsync(ct);
        _eventos.Publicar("listo", new { id = pedido.Id, titulo = pedido.Titulo });
        _eventos.Publicar("pedidos");
    }
}
