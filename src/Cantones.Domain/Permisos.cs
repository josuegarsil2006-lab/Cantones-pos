#nullable enable
namespace Cantones.Domain;

/// <summary>
/// Permisos individuales. Cada usuario tiene su propia lista: dos gerentes pueden tener permisos distintos.
/// El servidor valida cada permiso; esconder un botón no alcanza.
/// </summary>
[Flags]
public enum Permiso : long
{
    Ninguno = 0,
    VerVentas = 1L << 0,
    CrearVentas = 1L << 1,
    AplicarDescuentos = 1L << 2,
    AnularFacturas = 1L << 3,
    ModificarPedidosEnviados = 1L << 4,
    Gastos = 1L << 5,
    VerReportes = 1L << 7,
    CobrarFiados = 1L << 8,
    ModificarProductos = 1L << 10,
    GestionarUsuarios = 1L << 11,
    ConfigurarSistema = 1L << 12,
    RestaurarRespaldos = 1L << 13,
    CerrarCaja = 1L << 14,
    VerBitacora = 1L << 17,
    VerPanelEnVivo = 1L << 18,
    PantallaCocina = 1L << 19,
    ReimprimirFacturas = 1L << 20,
    GestionarRespaldos = 1L << 21,
    Mandados = 1L << 22,
    GestionarClientes = 1L << 23,
    VerEstadisticas = 1L << 24,
}

public static class Permisos
{
    public static readonly IReadOnlyDictionary<Permiso, string> Nombres = new Dictionary<Permiso, string>
    {
        [Permiso.CrearVentas] = "Vender y cobrar",
        [Permiso.VerVentas] = "Ver facturas",
        [Permiso.ReimprimirFacturas] = "Reimprimir facturas",
        [Permiso.CobrarFiados] = "Ver y cobrar fiados",
        [Permiso.PantallaCocina] = "Ver lo mandado a cocina",
        [Permiso.AplicarDescuentos] = "Aplicar descuentos (con tope y motivo)",
        [Permiso.ModificarPedidosEnviados] = "Autorizar quitar platos ya enviados a cocina",
        [Permiso.AnularFacturas] = "Autorizar anular facturas",
        [Permiso.Mandados] = "Mandados (morosos)",
        [Permiso.Gastos] = "Registrar gastos",
        [Permiso.CerrarCaja] = "Cierre de caja",
        [Permiso.VerReportes] = "Ver reportes y estadísticas",
        [Permiso.VerPanelEnVivo] = "Ver el panel en vivo",
        [Permiso.VerBitacora] = "Ver la bitácora",
        [Permiso.ModificarProductos] = "Productos y precios",
        [Permiso.GestionarUsuarios] = "Usuarios",
        [Permiso.ConfigurarSistema] = "Ajustes, impresoras y red",
        [Permiso.GestionarRespaldos] = "Respaldos y diagnóstico",
        [Permiso.RestaurarRespaldos] = "Restaurar un respaldo",
        [Permiso.VerEstadisticas] = "Reportes y estadísticas completas",
        [Permiso.GestionarClientes] = "Base de clientes (buscar, editar, eliminar)",
    };

    /// <summary>El cajero vende rápido: cobra, aplica descuentos con motivo, ve facturas y fiados, y revisa lo mandado a cocina.</summary>
    public const Permiso Cajero = Permiso.VerVentas | Permiso.CrearVentas | Permiso.PantallaCocina | Permiso.AplicarDescuentos |
        Permiso.ReimprimirFacturas | Permiso.CobrarFiados;

    /// <summary>El gerente vende, autoriza con su PIN, maneja mandados, gastos, fiados y clientes. No ve bitácora, panel en vivo ni cierre de caja.</summary>
    public const Permiso Gerente = Cajero | Permiso.AnularFacturas | Permiso.ModificarPedidosEnviados | Permiso.Gastos |
        Permiso.VerReportes | Permiso.Mandados | Permiso.GestionarClientes;

    /// <summary>
    /// El administrador tiene todo lo del gerente y todo lo del sistema (productos, usuarios, impresoras, ajustes, respaldos,
    /// bitácora, reportes, panel en vivo, cierre). Lo único que no hace es vender.
    /// </summary>
    public const Permiso Administrador = (Cajero | Permiso.AnularFacturas | Permiso.ModificarPedidosEnviados | Permiso.Gastos |
        Permiso.VerReportes | Permiso.Mandados | Permiso.GestionarClientes | Permiso.CerrarCaja | Permiso.VerBitacora |
        Permiso.VerPanelEnVivo | Permiso.VerEstadisticas | Permiso.ModificarProductos | Permiso.GestionarUsuarios |
        Permiso.ConfigurarSistema | Permiso.RestaurarRespaldos | Permiso.GestionarRespaldos) & ~Permiso.CrearVentas;

    /// <summary>Permisos que existen hoy (los bits viejos que ya no se usan se descartan al leer).</summary>
    public static Permiso Validos => Nombres.Keys.Aggregate(Permiso.Ninguno, (a, b) => a | b);

    public static Permiso DelRol(Rol rol) => rol switch
    {
        Rol.Administrador => Administrador,
        Rol.Gerente => Gerente,
        _ => Cajero,
    };

    public static IEnumerable<Permiso> Lista(Permiso p) => Nombres.Keys.Where(k => p.HasFlag(k));
}
