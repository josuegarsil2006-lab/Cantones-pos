#nullable enable
namespace Cantones.Domain.Entidades;

/// <summary>Cuenta abierta: una mesa, un pedido para llevar, un delivery o una venta rápida.</summary>
public sealed partial class Pedido
{
    private readonly List<PedidoItem> _items = new();

    private Pedido() { }

    public Pedido(TipoOrden tipo, int numero, int? numeroMesa, int usuarioId, string empleado, DateTime ahora)
    {
        if (tipo == TipoOrden.Mesa && (numeroMesa is null || numeroMesa <= 0))
            throw new ErrorDeNegocio("Elegí una mesa para abrir la cuenta.");
        Tipo = tipo;
        Numero = numero;
        NumeroMesa = tipo == TipoOrden.Mesa ? numeroMesa : null;
        UsuarioId = usuarioId;
        NombreEmpleado = empleado;
        AbiertoEn = ahora;
        Estado = EstadoPedido.Abierto;
    }

    public int Id { get; private set; }
    public TipoOrden Tipo { get; private set; }
    public int Numero { get; private set; }
    public int? NumeroMesa { get; private set; }
    public int UsuarioId { get; private set; }
    public string NombreEmpleado { get; private set; } = string.Empty;
    public DateTime AbiertoEn { get; private set; }
    public EstadoPedido Estado { get; private set; }
    public EstadoCocina EstadoCocina { get; private set; }
    public DateTime? EnviadoCocinaEn { get; private set; }
    public DateTime? ListoEn { get; private set; }
    public string? NombreCliente { get; private set; }
    public DatosEntrega? Entrega { get; private set; }
    public IReadOnlyList<PedidoItem> Items => _items;

    /// <summary>Solo para almacenes sin base de datos (modo demostración y pruebas).</summary>
    internal void FijarIdentificadores(int id, Func<int> siguienteIdItem)
    {
        Id = id;
        foreach (var item in _items.Where(i => i.Id == 0)) item.FijarId(siguienteIdItem(), id);
    }

    public decimal Subtotal => Dinero.Redondear(_items.Sum(i => i.Subtotal));
    public decimal CostoEnvio => Tipo == TipoOrden.Delivery ? Entrega?.CostoEnvio ?? 0m : 0m;
    public decimal Total => Dinero.Redondear(Math.Max(0m, Subtotal - MontoDescuento) + CostoEnvio);
    public bool TienePendientesDeCocina => _items.Any(i => i.CantidadPorEnviar > 0);

    public string Titulo => Tipo switch
    {
        TipoOrden.Mesa => $"Mesa {NumeroMesa}",
        TipoOrden.ParaLlevar => $"Para llevar #{Numero}",
        TipoOrden.Delivery => $"Delivery #{Numero}",
        _ => $"Venta rápida #{Numero}",
    };

    public PedidoItem AgregarProducto(Producto producto, int cantidad, string modificadores, string? nota)
    {
        AsegurarAbierto();
        if (!producto.Disponible) throw new ErrorDeNegocio($"{producto.Nombre} no está disponible.");
        var existente = _items.FirstOrDefault(i => i.Coincide(producto.Id, modificadores, nota));
        if (existente is not null)
        {
            existente.CambiarCantidad(existente.Cantidad + cantidad);
            return existente;
        }
        var item = new PedidoItem(producto.Id, producto.Nombre, producto.Precio, cantidad, modificadores, nota);
        _items.Add(item);
        return item;
    }

    public void CambiarCantidad(int itemId, int cantidad)
    {
        AsegurarAbierto();
        BuscarItem(itemId).CambiarCantidad(cantidad);
    }

    public void CambiarNota(int itemId, string modificadores, string? nota)
    {
        AsegurarAbierto();
        BuscarItem(itemId).CambiarNota(modificadores, nota);
    }

    public void QuitarItem(int itemId)
    {
        AsegurarAbierto();
        var item = BuscarItem(itemId);
        if (item.CantidadEnviada > 0) throw new ErrorDeNegocio("Ese plato ya salió a cocina. Pedí al gerente que lo anule.");
        _items.Remove(item);
    }

    public void AsignarCliente(string? nombreCliente, DatosEntrega? entrega)
    {
        AsegurarAbierto();
        NombreCliente = string.IsNullOrWhiteSpace(nombreCliente) ? null : nombreCliente.Trim();
        if (Tipo == TipoOrden.Delivery) Entrega = entrega;
    }

    /// <summary>Marca lo nuevo como enviado y devuelve solo esas líneas para la comanda.</summary>
    public IReadOnlyList<(string Nombre, int Cantidad, string Modificadores, string? Nota)> EnviarACocina(DateTime ahora)
    {
        AsegurarAbierto();
        var nuevos = _items.Where(i => i.CantidadPorEnviar > 0)
            .Select(i => (i.Nombre, i.CantidadPorEnviar, i.Modificadores, i.Nota)).ToList();
        if (nuevos.Count == 0) throw new ErrorDeNegocio("No hay platos nuevos para mandar a cocina.");
        foreach (var item in _items) item.MarcarEnviado();
        EstadoCocina = EstadoCocina.EnCocina;
        EnviadoCocinaEn ??= ahora;
        ListoEn = null;
        return nuevos;
    }

    public void MarcarListoEnCocina(DateTime ahora)
    {
        if (EstadoCocina != EstadoCocina.EnCocina) throw new ErrorDeNegocio("Ese pedido no está en cocina.");
        EstadoCocina = EstadoCocina.Listo;
        ListoEn = ahora;
    }

    public void MarcarCobrado()
    {
        AsegurarAbierto();
        if (_items.Count == 0) throw new ErrorDeNegocio("La cuenta está vacía.");
        if (Tipo == TipoOrden.Delivery && (Entrega is null || !Entrega.EstaCompleta))
            throw new ErrorDeNegocio("Faltan los datos de entrega del delivery.");
        Estado = EstadoPedido.Cobrado;
    }

    public void Cancelar()
    {
        AsegurarAbierto();
        if (_items.Any(i => i.CantidadEnviada > 0))
            throw new ErrorDeNegocio("Esta cuenta ya tiene platos en cocina. Solo el gerente puede anularla.");
        Estado = EstadoPedido.Cancelado;
    }

    private PedidoItem BuscarItem(int itemId) =>
        _items.FirstOrDefault(i => i.Id == itemId) ?? throw new ErrorDeNegocio("Ese plato ya no está en la cuenta.");

    private void AsegurarAbierto()
    {
        if (Estado != EstadoPedido.Abierto) throw new ErrorDeNegocio("Esta cuenta ya está cerrada.");
    }
}
