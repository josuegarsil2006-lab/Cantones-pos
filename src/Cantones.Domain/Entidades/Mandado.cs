#nullable enable
namespace Cantones.Domain.Entidades;

public enum TipoMovimientoMandado { Cargo = 1, Abono = 2 }

/// <summary>
/// Persona que le debe al negocio (morosos / mandados), como en el sistema anterior:
/// "Juan el mandado debe C$ 300". Se le puede sumar deuda, recibir abonos o marcar pagado.
/// </summary>
public sealed class Mandado : Entidad
{
    private readonly List<MovimientoMandado> _movimientos = new();

    private Mandado() { }

    public static Mandado Crear(string nombre, decimal monto, string? nota, string usuario, DateTime ahora)
    {
        if (string.IsNullOrWhiteSpace(nombre) || nombre.Trim().Length < 2) throw new ErrorDeNegocio("Escribí el nombre de la persona.");
        var m = new Mandado { Nombre = Recortar(nombre, 80), Fecha = ahora };
        m.Sumar(monto, nota, usuario, ahora);
        return m;
    }

    public string Nombre { get; private set; } = string.Empty;
    public decimal Saldo { get; private set; }
    public string? Nota { get; private set; }
    public DateTime Fecha { get; private set; }
    public DateTime UltimoMovimiento { get; private set; }
    public bool Pagado => Saldo <= 0;
    public DateTime? FechaPago { get; private set; }
    public IReadOnlyList<MovimientoMandado> Movimientos => _movimientos;

    public void Sumar(decimal monto, string? nota, string usuario, DateTime ahora)
    {
        ValidarMonto(monto);
        Saldo = Dinero.Redondear(Saldo + monto);
        FechaPago = null;
        Registrar(TipoMovimientoMandado.Cargo, monto, nota, usuario, ahora);
        if (!string.IsNullOrWhiteSpace(nota)) Nota = Recortar(nota, 200);
    }

    public void Abonar(decimal monto, string? nota, string usuario, DateTime ahora)
    {
        ValidarMonto(monto);
        if (Pagado) throw new ErrorDeNegocio($"{Nombre} no debe nada.");
        if (monto > Saldo) throw new ErrorDeNegocio($"{Nombre} solo debe C$ {Saldo:N2}.");
        Saldo = Dinero.Redondear(Saldo - monto);
        if (Pagado) FechaPago = ahora;
        Registrar(TipoMovimientoMandado.Abono, monto, nota, usuario, ahora);
    }

    /// <summary>Paga todo lo que debe de una vez.</summary>
    public void PagarTodo(string usuario, DateTime ahora) => Abonar(Saldo, "Pagó todo", usuario, ahora);

    private void Registrar(TipoMovimientoMandado tipo, decimal monto, string? nota, string usuario, DateTime ahora)
    {
        _movimientos.Add(new MovimientoMandado(tipo, Dinero.Redondear(monto), nota, usuario, ahora));
        UltimoMovimiento = ahora;
    }

    private static void ValidarMonto(decimal monto)
    {
        if (monto <= 0) throw new ErrorDeNegocio("El monto tiene que ser mayor a cero.");
        if (monto > 1_000_000) throw new ErrorDeNegocio("Ese monto es demasiado grande.");
    }

    private static string Recortar(string s, int max) => s.Trim().Length > max ? s.Trim()[..max] : s.Trim();

    internal override IEnumerable<Entidad> Hijas() => _movimientos;
    internal override void DespuesDeId() { foreach (var x in _movimientos) x.FijarPadre(Id); }
}

public sealed class MovimientoMandado : Entidad
{
    private MovimientoMandado() { }

    internal MovimientoMandado(TipoMovimientoMandado tipo, decimal monto, string? nota, string usuario, DateTime fecha)
    {
        Tipo = tipo;
        Monto = monto;
        Nota = string.IsNullOrWhiteSpace(nota) ? null : nota.Trim().Length > 200 ? nota.Trim()[..200] : nota.Trim();
        Usuario = usuario;
        Fecha = fecha;
    }

    public int MandadoId { get; private set; }
    public TipoMovimientoMandado Tipo { get; private set; }
    public decimal Monto { get; private set; }
    public string? Nota { get; private set; }
    public string Usuario { get; private set; } = string.Empty;
    public DateTime Fecha { get; private set; }

    internal void FijarPadre(int id) => MandadoId = id;
}

/// <summary>
/// Registro de "Mandado a cocina": cada vez que se manda algo a cocina queda guardado qué se mandó,
/// de qué cuenta, cuánto vale y quién lo mandó (igual que en el sistema anterior).
/// </summary>
public sealed class EventoCocina : Entidad
{
    private EventoCocina() { }

    public EventoCocina(Pedido pedido, IReadOnlyList<(string Nombre, int Cantidad, string Modificadores, string? Nota)> lineas,
        IReadOnlyDictionary<string, decimal> precios, string usuario, DateTime ahora, bool esAgregado)
    {
        Fecha = ahora;
        PedidoId = pedido.Id;
        Tipo = pedido.Tipo;
        Titulo = pedido.Titulo;
        NombreCliente = pedido.NombreCliente;
        Usuario = usuario;
        EsAgregado = esAgregado;
        Unidades = lineas.Sum(l => l.Cantidad);
        Detalle = string.Join("\n", lineas.Select(l => Linea(l)));
        Monto = Dinero.Redondear(lineas.Sum(l => l.Cantidad * precios.GetValueOrDefault(l.Nombre)));
    }

    public DateTime Fecha { get; private set; }
    public int PedidoId { get; private set; }
    public TipoOrden Tipo { get; private set; }
    public string Titulo { get; private set; } = string.Empty;
    public string? NombreCliente { get; private set; }
    /// <summary>Una línea por plato: "2 x Alitas BBQ (6 pzs.) — sin cebolla" (lo que va después de la raya es para cocina).</summary>
    public string Detalle { get; private set; } = string.Empty;
    public int Unidades { get; private set; }
    public decimal Monto { get; private set; }
    public string Usuario { get; private set; } = string.Empty;
    /// <summary>True si la cuenta ya había mandado algo antes (es un agregado).</summary>
    public bool EsAgregado { get; private set; }

    private static string Linea((string Nombre, int Cantidad, string Modificadores, string? Nota) l)
    {
        var extra = string.Join(" · ", new[] { l.Modificadores, l.Nota ?? "" }.Where(x => !string.IsNullOrWhiteSpace(x)));
        return extra.Length == 0 ? $"{l.Cantidad} x {l.Nombre}" : $"{l.Cantidad} x {l.Nombre} — {extra}";
    }
}
