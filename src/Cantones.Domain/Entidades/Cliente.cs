#nullable enable
namespace Cantones.Domain.Entidades;

/// <summary>Cliente de delivery (como clientes_delivery del sistema anterior): se busca por teléfono o nombre al tomar el pedido.</summary>
public sealed class Cliente : Entidad
{
    private Cliente() { }

    public Cliente(string nombre, string? telefono, string? direccion, string? referencia, string? notas, DateTime ahora)
    {
        Cambiar(nombre, telefono, direccion, referencia, notas);
        FechaCreacion = ahora;
    }

    public string Nombre { get; private set; } = string.Empty;
    public string? Telefono { get; private set; }
    public string? Direccion { get; private set; }
    public string? Referencia { get; private set; }
    public string? Notas { get; private set; }
    public DateTime FechaCreacion { get; private set; }
    public DateTime? FechaUltimoPedido { get; private set; }
    public int TotalPedidos { get; private set; }

    public void Cambiar(string nombre, string? telefono, string? direccion, string? referencia, string? notas)
    {
        if (string.IsNullOrWhiteSpace(nombre) || nombre.Trim().Length < 2) throw new ErrorDeNegocio("Escribí el nombre del cliente.");
        Nombre = Texto(nombre, 120)!;
        Telefono = Texto(telefono, 40);
        Direccion = Texto(direccion, 300);
        Referencia = Texto(referencia, 300);
        Notas = Texto(notas, 300);
    }

    public void RegistrarPedido(DateTime fecha)
    {
        TotalPedidos++;
        if (FechaUltimoPedido is null || fecha > FechaUltimoPedido) FechaUltimoPedido = fecha;
    }

    /// <summary>Solo para traer el historial del sistema anterior tal cual.</summary>
    public static Cliente Importar(string nombre, string? telefono, string? direccion, string? referencia, string? notas,
        DateTime creado, DateTime? ultimo, int pedidos)
    {
        var c = new Cliente(nombre, telefono, direccion, referencia, notas, creado);
        c.FechaUltimoPedido = ultimo;
        c.TotalPedidos = Math.Max(0, pedidos);
        return c;
    }

    private static string? Texto(string? s, int max)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        var t = s.Trim();
        return t.Length > max ? t[..max] : t;
    }
}
