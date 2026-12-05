#nullable enable
using Cantones.Domain;

namespace Cantones.Application.Ajustes;

/// <summary>Cada sección del Centro de Ajustes. Validar() se ejecuta en el servidor antes de guardar.</summary>
public interface ISeccionAjustes
{
    void Validar();
}

internal static class Regla
{
    public static void Texto(string? valor, string campo, int max, bool requerido = false)
    {
        if (requerido && string.IsNullOrWhiteSpace(valor)) throw new ErrorDeNegocio($"Falta: {campo}.");
        if ((valor ?? "").Length > max) throw new ErrorDeNegocio($"{campo}: máximo {max} letras.");
    }

    public static void Rango(decimal valor, decimal min, decimal max, string campo)
    {
        if (valor < min || valor > max) throw new ErrorDeNegocio($"{campo}: debe estar entre {min} y {max}.");
    }
}

/// <summary>1. Información del negocio (sale en la factura).</summary>
public sealed class AjustesNegocio : ISeccionAjustes
{
    public string NombreComercial { get; set; } = "Cantones Mis Delicias";
    public string RazonSocial { get; set; } = "";
    public string Ruc { get; set; } = "";
    public string DireccionLinea1 { get; set; } = "";
    public string DireccionLinea2 { get; set; } = "";
    public string Telefono { get; set; } = "";
    public string MensajeFinal1 { get; set; } = "Que Dios te bendiga";
    public string MensajeFinal2 { get; set; } = "Gracias por su compra";

    public void Validar()
    {
        Regla.Texto(NombreComercial, "Nombre comercial", 80, true);
        foreach (var (v, n) in new[] { (RazonSocial, "Razón social"), (DireccionLinea1, "Dirección"), (DireccionLinea2, "Dirección 2"),
                     (MensajeFinal1, "Mensaje final"), (MensajeFinal2, "Mensaje final 2") })
            Regla.Texto(v, n, 120);
        Regla.Texto(Ruc, "RUC", 30);
        Regla.Texto(Telefono, "Teléfono", 40);
    }
}

/// <summary>2. Moneda, tipo de cambio y bancos para transferencias.</summary>
public sealed class AjustesMoneda : ISeccionAjustes
{
    public decimal TipoCambioDolar { get; set; } = 36.60m;
    public bool AceptarDolares { get; set; } = true;
    public List<string> Bancos { get; set; } = new() { "LAFISE - Córdobas", "LAFISE - Dólares", "BAC - Córdobas", "BAC - Dólares", "AVANZ - Córdobas", "BDF - Córdobas" };

    public void Validar()
    {
        Regla.Rango(TipoCambioDolar, 1m, 1000m, "Tipo de cambio");
        if (Bancos.Count == 0 || Bancos.Any(b => string.IsNullOrWhiteSpace(b) || b.Length > 60)) throw new ErrorDeNegocio("Revisá la lista de bancos.");
    }
}

/// <summary>3. Factura e impresoras. Las impresoras se traen tal cual del sistema anterior.</summary>
public sealed class AjustesFactura : ISeccionAjustes
{
    public string ImpresoraCaja { get; set; } = "";
    public string ImpresoraCocina { get; set; } = "";
    public string ImpresoraGaveta { get; set; } = "";
    /// <summary>Si está apagado, al cobrar no se imprime (igual se puede reimprimir desde Facturas).</summary>
    public bool ImprimirAlCobrar { get; set; } = true;
    public bool ImprimirComandaAlEnviar { get; set; } = true;
    public bool HojaDeEntregaEnDelivery { get; set; } = true;
    public bool MostrarLogo { get; set; } = true;
    public bool MostrarRuc { get; set; } = true;
    public bool MostrarCajero { get; set; } = true;
    public bool MarcarCopiaEnReimpresion { get; set; } = true;

    public void Validar()
    {
        Regla.Texto(ImpresoraCaja, "Impresora de caja", 200);
        Regla.Texto(ImpresoraCocina, "Impresora de cocina", 200);
        Regla.Texto(ImpresoraGaveta, "Impresora de la gaveta", 200);
    }
}

/// <summary>4. Ventas y cobros (reglas que el servidor hace cumplir).</summary>
public sealed class AjustesVentas : ISeccionAjustes
{
    public bool PermitirDescuentos { get; set; } = true;
    public decimal DescuentoMaximoPorcentaje { get; set; } = 30;
    public bool PermitirPagosMixtos { get; set; } = true;
    /// <summary>Permite "Pendiente de pago" (fiado) al cobrar.</summary>
    public bool PermitirFiado { get; set; } = true;
    public int MinutosAlertaCuentaAbierta { get; set; } = 60;
    /// <summary>Cuántos cuadritos de "Pedidos" (para llevar) y de "Delivery" salen en Ventas, como en el sistema anterior.</summary>
    public int CuadritosParaLlevar { get; set; } = 16;
    public int CuadritosDelivery { get; set; } = 16;

    public void Validar()
    {
        Regla.Rango(DescuentoMaximoPorcentaje, 0, 100, "Descuento máximo");
        Regla.Rango(MinutosAlertaCuentaAbierta, 5, 600, "Minutos de alerta");
        Regla.Rango(CuadritosParaLlevar, 4, 60, "Cuadritos de pedidos para llevar");
        Regla.Rango(CuadritosDelivery, 4, 60, "Cuadritos de delivery");
    }
}

/// <summary>5. Delivery: tarifa de envío y repartidores.</summary>
public sealed class AjustesDelivery : ISeccionAjustes
{
    public decimal TarifaEnvio { get; set; } = 40;
    public List<string> Repartidores { get; set; } = new();

    public void Validar()
    {
        Regla.Rango(TarifaEnvio, 0, 5000, "Tarifa de envío");
        if (Repartidores.Any(r => string.IsNullOrWhiteSpace(r) || r.Length > 60)) throw new ErrorDeNegocio("Revisá la lista de repartidores.");
    }
}

/// <summary>6. Caja y cierre: fondo inicial y billetes para contar.</summary>
public sealed class AjustesCaja : ISeccionAjustes
{
    public decimal FondoInicial { get; set; } = 1000;
    public List<decimal> Billetes { get; set; } = new() { 1000, 500, 200, 100, 50, 20, 10, 5, 1 };
    public List<decimal> BilletesDolar { get; set; } = new() { 100, 50, 20, 10, 5, 1 };

    public void Validar()
    {
        Regla.Rango(FondoInicial, 0, 1000000, "Fondo inicial");
        if (Billetes.Count == 0 || Billetes.Any(b => b <= 0 || b > 100000)) throw new ErrorDeNegocio("Revisá los billetes en córdobas.");
        if (BilletesDolar.Any(b => b <= 0 || b > 1000)) throw new ErrorDeNegocio("Revisá los billetes en dólares.");
    }
}

/// <summary>7. Usuarios y seguridad.</summary>
public sealed class AjustesSeguridad : ISeccionAjustes
{
    public int HorasSesion { get; set; } = 12;
    public int IntentosMaximos { get; set; } = 5;
    public int MinutosBloqueo { get; set; } = 5;
    public int LongitudMinimaContrasena { get; set; } = 8;
    public bool ExigirMayuscula { get; set; }
    public bool ExigirSimbolo { get; set; }
    public int MinutosInactividadCierre { get; set; }

    public void Validar()
    {
        Regla.Rango(HorasSesion, 1, 24, "Horas de sesión");
        Regla.Rango(IntentosMaximos, 3, 10, "Intentos máximos");
        Regla.Rango(MinutosBloqueo, 1, 120, "Minutos de bloqueo");
        Regla.Rango(LongitudMinimaContrasena, 8, 64, "Longitud mínima");
        Regla.Rango(MinutosInactividadCierre, 0, 600, "Cierre por inactividad");
    }
}

/// <summary>8. Respaldos y nube.</summary>
public sealed class AjustesRespaldos : ISeccionAjustes
{
    public bool Automatico { get; set; } = true;
    public int CadaHoras { get; set; } = 6;
    public int CopiasConservadas { get; set; } = 30;
    public string CarpetaExterna { get; set; } = "";

    public void Validar()
    {
        Regla.Rango(CadaHoras, 1, 168, "Frecuencia (horas)");
        Regla.Rango(CopiasConservadas, 3, 365, "Copias conservadas");
        Regla.Texto(CarpetaExterna, "Carpeta externa", 260);
        if (CarpetaExterna.Contains("..")) throw new ErrorDeNegocio("La carpeta externa no puede contener '..'.");
    }
}

/// <summary>9. Apariencia de la pantalla.</summary>
public sealed class AjustesApariencia : ISeccionAjustes
{
    public string Tema { get; set; } = "claro";
    public string TamanoLetra { get; set; } = "normal";

    public void Validar()
    {
        if (Tema is not ("claro" or "oscuro")) throw new ErrorDeNegocio("Tema no válido.");
        if (TamanoLetra is not ("normal" or "grande")) throw new ErrorDeNegocio("Tamaño de letra no válido.");
    }
}

/// <summary>Las secciones de Ajustes. Cada una cambia algo real del sistema (nada de opciones de adorno).</summary>
public static class CatalogoAjustes
{
    public static readonly IReadOnlyDictionary<string, (Type Tipo, string Titulo, string Descripcion)> Secciones =
        new Dictionary<string, (Type, string, string)>
        {
            ["negocio"] = (typeof(AjustesNegocio), "Información del negocio", "Nombre, RUC, dirección y mensajes de la factura"),
            ["moneda"] = (typeof(AjustesMoneda), "Moneda y bancos", "Tipo de cambio del dólar y bancos para transferencias"),
            ["factura"] = (typeof(AjustesFactura), "Factura e impresoras", "Impresoras de caja, cocina y gaveta; qué se imprime"),
            ["ventas"] = (typeof(AjustesVentas), "Ventas y cobros", "Descuentos, fiado (pendiente de pago) y pagos mixtos"),
            ["delivery"] = (typeof(AjustesDelivery), "Delivery", "Tarifa de envío y repartidores"),
            ["caja"] = (typeof(AjustesCaja), "Caja y cierre", "Fondo inicial y billetes para contar"),
            ["seguridad"] = (typeof(AjustesSeguridad), "Usuarios y seguridad", "Sesiones, bloqueos y contraseñas"),
            ["respaldos"] = (typeof(AjustesRespaldos), "Respaldos y nube", "Copias automáticas y carpeta de Google Drive"),
            ["apariencia"] = (typeof(AjustesApariencia), "Apariencia", "Tema claro u oscuro y tamaño de letra"),
        };
}
