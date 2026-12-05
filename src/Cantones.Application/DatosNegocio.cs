#nullable enable
namespace Cantones.Application;

/// <summary>Datos del negocio que salen en la factura. Se arman con lo guardado en Ajustes.</summary>
public sealed class DatosNegocio
{
    public string Nombre { get; set; } = "Cantones Mis Delicias";
    public string DireccionLinea1 { get; set; } = string.Empty;
    public string DireccionLinea2 { get; set; } = string.Empty;
    public string Ruc { get; set; } = string.Empty;
    public string Telefono { get; set; } = string.Empty;
    public decimal TipoCambioDolar { get; set; } = 36.60m;
    public List<string> Bancos { get; set; } = new();
    public string MensajeFinal1 { get; set; } = "Que Dios te bendiga";
    public string MensajeFinal2 { get; set; } = "Gracias por su compra";
    public bool MostrarRuc { get; set; } = true;
    public bool MostrarCajero { get; set; } = true;
    public bool MostrarLogo { get; set; } = true;
    public string ImpresoraCaja { get; set; } = string.Empty;
    public string ImpresoraCocina { get; set; } = string.Empty;
    public string ImpresoraGaveta { get; set; } = string.Empty;
    public bool ImprimirAlCobrar { get; set; } = true;
    public bool ImprimirComanda { get; set; } = true;
    /// <summary>Carpeta de Google Drive (u otra nube sincronizada) donde se copian los respaldos.</summary>
    public string CarpetaNube { get; set; } = string.Empty;
}
