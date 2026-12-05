#nullable enable
using Cantones.Application.Ajustes;
using Cantones.Application.Documentos;
using Cantones.Application.Dtos;
using Cantones.Application.Interfaces;
using Cantones.Application.Seguridad;
using Cantones.Domain;
using Cantones.Domain.Entidades;

namespace Cantones.Application.CasosDeUso;

public sealed class ServicioPedidos
{
    private readonly IRepositorioPedidos _pedidos;
    private readonly IRepositorioProductos _productos;
    private readonly IRepositorioMesas _mesas;
    private readonly IUnidadDeTrabajo _uow;
    private readonly IReloj _reloj;
    private readonly IFabricaDocumentos _documentos;
    private readonly ServicioConsecutivos _consecutivos;
    private readonly ServicioAuditoria _auditoria;
    private readonly IEventos _eventos;
    private readonly IDatos _datos;

    private readonly AlmacenAjustes _ajustes;

    public ServicioPedidos(IRepositorioPedidos pedidos, IRepositorioProductos productos, IRepositorioMesas mesas,
        IUnidadDeTrabajo uow, IReloj reloj, IFabricaDocumentos documentos, ServicioConsecutivos consecutivos,
        ServicioAuditoria auditoria, IEventos eventos, IDatos datos, AlmacenAjustes ajustes)
    {
        _ajustes = ajustes;
        _consecutivos = consecutivos;
        _auditoria = auditoria;
        _eventos = eventos;
        _datos = datos;
        _pedidos = pedidos;
        _productos = productos;
        _mesas = mesas;
        _uow = uow;
        _reloj = reloj;
        _documentos = documentos;
    }

    public async Task<IReadOnlyList<PedidoDto>> ListarAbiertosAsync(CancellationToken ct)
    {
        var lista = await _pedidos.ListarAbiertosAsync(ct);
        return lista.OrderBy(p => p.AbiertoEn).Select(p => Mapeador.APedido(p, _reloj.Ahora)).ToList();
    }

    public async Task<PedidoDto> ObtenerAsync(int id, CancellationToken ct) =>
        Mapeador.APedido(await Buscar(id, ct), _reloj.Ahora);

    public async Task<IReadOnlyList<MesaDto>> MapaDeMesasAsync(CancellationToken ct)
    {
        var mesas = await _mesas.ListarAsync(ct);
        var abiertos = (await _pedidos.ListarAbiertosAsync(ct)).Where(p => p.Tipo == TipoOrden.Mesa)
            .GroupBy(p => p.NumeroMesa ?? 0).ToDictionary(g => g.Key, g => g.First());
        return mesas.OrderBy(m => m.Numero).Select(m => abiertos.TryGetValue(m.Numero, out var p)
            ? new MesaDto(m.Numero, m.Sillas, p.Id, p.NombreCliente, p.Total, p.Items.Sum(i => i.Cantidad),
                Mapeador.Minutos(p.AbiertoEn, _reloj.Ahora), p.EstadoCocina)
            : new MesaDto(m.Numero, m.Sillas, null, null, 0m, 0, null, null)).ToList();
    }

    public async Task<PedidoDto> AbrirAsync(AbrirPedidoCmd cmd, ContextoUsuario quien, CancellationToken ct)
    {
        quien.Exigir(Permiso.CrearVentas);
        if (cmd.Tipo == TipoOrden.Mesa)
        {
            if (cmd.NumeroMesa is null || !await _mesas.ExisteAsync(cmd.NumeroMesa.Value, ct))
                throw new ErrorDeNegocio("Esa mesa no existe.");
            var existente = await _pedidos.ObtenerAbiertoDeMesaAsync(cmd.NumeroMesa.Value, ct);
            if (existente is not null) return Mapeador.APedido(existente, _reloj.Ahora);
        }
        if (cmd.Tipo is TipoOrden.ParaLlevar or TipoOrden.Delivery && cmd.NumeroMesa is > 0)
        {
            var abiertos = await _pedidos.ListarAbiertosAsync(ct);
            var ocupado = abiertos.FirstOrDefault(p => p.Tipo == cmd.Tipo && p.Numero == cmd.NumeroMesa);
            if (ocupado is not null) return Mapeador.APedido(ocupado, _reloj.Ahora);
        }
        var ahora = _reloj.Ahora;
        var numero = await NumeroAsync(cmd, ahora, ct);
        var pedido = new Pedido(cmd.Tipo, numero, cmd.NumeroMesa, quien.Id, quien.NombreCompleto, ahora);
        pedido.AsignarCliente(cmd.NombreCliente, null);
        _pedidos.Agregar(pedido);
        await _uow.GuardarCambiosAsync(ct);
        _eventos.Publicar("pedidos");
        return Mapeador.APedido(pedido, ahora);
    }

    /// <summary>
    /// Mesa: sin número. Para llevar y Delivery: el número del cuadrito que tocó el cajero (Pedido 3, Delivery 5),
    /// o el primero libre. Venta rápida: el siguiente del día (Pendiente 1, 2…).
    /// </summary>
    private async Task<int> NumeroAsync(AbrirPedidoCmd cmd, DateTime ahora, CancellationToken ct)
    {
        if (cmd.Tipo == TipoOrden.Mesa) return 0;
        if (cmd.Tipo == TipoOrden.VentaRapida) return await _consecutivos.SiguienteAsync($"pedido:{cmd.Tipo}:{ahora:yyyyMMdd}", ct);
        if (cmd.NumeroMesa is > 0 and <= 200) return cmd.NumeroMesa.Value;
        var usados = (await _pedidos.ListarAbiertosAsync(ct)).Where(p => p.Tipo == cmd.Tipo).Select(p => p.Numero).ToHashSet();
        return Enumerable.Range(1, 500).First(n => !usados.Contains(n));
    }

    public async Task<PedidoDto> AgregarItemAsync(int pedidoId, AgregarItemCmd cmd, CancellationToken ct)
    {
        var pedido = await Buscar(pedidoId, ct);
        var producto = await _productos.ObtenerAsync(cmd.ProductoId, ct) ?? throw new ErrorDeNegocio("Ese producto no existe.");
        pedido.AgregarProducto(producto, cmd.Cantidad <= 0 ? 1 : cmd.Cantidad, Limpiar(cmd.Modificadores) ?? "", Limpiar(cmd.Nota));
        return await Guardar(pedido, ct);
    }

    public async Task<PedidoDto> CambiarCantidadAsync(int pedidoId, int itemId, int cantidad, ContextoUsuario quien, CancellationToken ct)
    {
        var pedido = await Buscar(pedidoId, ct);
        var item = pedido.Items.FirstOrDefault(i => i.Id == itemId) ?? throw new ErrorDeNegocio("Ese plato ya no está en la cuenta.");
        var (antes, nombre) = (item.Cantidad, item.Nombre);
        if (cantidad <= 0) pedido.QuitarItem(itemId);
        else pedido.CambiarCantidad(itemId, cantidad);
        var dto = await Guardar(pedido, ct);
        if (cantidad < antes)
            await _auditoria.RegistrarAsync(quien, "Ventas", "Quitar plato", $"{nombre}: {antes} → {Math.Max(0, cantidad)} en {pedido.Titulo}",
                null, NivelAuditoria.Info, ct);
        return dto;
    }

    public async Task<PedidoDto> CambiarNotaAsync(int pedidoId, int itemId, NotaItemCmd cmd, CancellationToken ct)
    {
        var pedido = await Buscar(pedidoId, ct);
        pedido.CambiarNota(itemId, Limpiar(cmd.Modificadores) ?? "", Limpiar(cmd.Nota));
        return await Guardar(pedido, ct);
    }

    public async Task<PedidoDto> AsignarClienteAsync(int pedidoId, ClienteCmd cmd, CancellationToken ct)
    {
        var pedido = await Buscar(pedidoId, ct);
        var entrega = pedido.Tipo == TipoOrden.Delivery
            ? DatosEntrega.Crear(cmd.Telefono ?? "", cmd.Direccion ?? "", cmd.Referencia, cmd.CostoEnvio, cmd.Repartidor)
            : null;
        pedido.AsignarCliente(Limpiar(cmd.NombreCliente), entrega);
        await GuardarClienteAsync(Limpiar(cmd.NombreCliente), cmd.Telefono, cmd.Direccion, cmd.Referencia, ct);
        return await Guardar(pedido, ct);
    }

    /// <summary>Guarda en la base de clientes a quien se le toma el pedido (por teléfono; si no hay, por nombre) o le actualiza los datos.</summary>
    private async Task GuardarClienteAsync(string? nombre, string? telefono, string? direccion, string? referencia, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(nombre)) return;
        var tel = string.IsNullOrWhiteSpace(telefono) ? null : telefono.Trim();
        var dir = string.IsNullOrWhiteSpace(direccion) ? null : direccion.Trim();
        var refe = string.IsNullOrWhiteSpace(referencia) ? null : referencia.Trim();
        var c = tel is not null
            ? await _datos.PrimeroAsync(_datos.Consulta<Cliente>().Where(x => x.Telefono == tel), ct)
            : await _datos.PrimeroAsync(_datos.Consulta<Cliente>().Where(x => x.Nombre == nombre && x.Telefono == null), ct);
        if (c is null) _datos.Agregar(new Cliente(nombre, tel, dir, refe, null, _reloj.Ahora));
        else c.Cambiar(nombre, tel ?? c.Telefono, dir ?? c.Direccion, refe ?? c.Referencia, c.Notas);
    }

    /// <summary>La cuenta para enseñarle al cliente antes de cobrar (no cambia nada en el pedido).</summary>
    public async Task<DocumentoImpresion> PrefacturaAsync(int pedidoId, CancellationToken ct) =>
        _documentos.CrearPrefactura(await Buscar(pedidoId, ct), _ajustes.DatosFactura(), _reloj.Ahora);

    /// <summary>Manda lo nuevo a cocina y lo deja anotado en "Mandado a cocina" (qué, de qué cuenta, cuánto y quién).</summary>
    public async Task<DocumentoImpresion> MandarACocinaAsync(int pedidoId, ContextoUsuario quien, CancellationToken ct)
    {
        var pedido = await Buscar(pedidoId, ct);
        var ahora = _reloj.Ahora;
        var esAgregado = pedido.Items.Any(i => i.CantidadEnviada > 0);
        var nuevos = pedido.EnviarACocina(ahora);
        var precios = pedido.Items.GroupBy(i => i.Nombre).ToDictionary(g => g.Key, g => g.First().PrecioUnitario);
        _datos.Agregar(new EventoCocina(pedido, nuevos, precios, quien.NombreCompleto, ahora, esAgregado));
        await _uow.GuardarCambiosAsync(ct);
        _eventos.Publicar("cocina", new { titulo = pedido.Titulo });
        return _documentos.CrearComanda(pedido, nuevos, ahora);
    }

    private async Task<PedidoDto> Guardar(Pedido pedido, CancellationToken ct)
    {
        await _uow.GuardarCambiosAsync(ct);
        _eventos.Publicar("pedidos");
        return Mapeador.APedido(pedido, _reloj.Ahora);
    }

    private async Task<Pedido> Buscar(int id, CancellationToken ct) =>
        await _pedidos.ObtenerAsync(id, ct) ?? throw new ErrorDeNegocio("Esa cuenta ya no existe.");

    private static string? Limpiar(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto)) return null;
        var t = texto.Trim();
        return t.Length > 200 ? t[..200] : t;
    }
}
