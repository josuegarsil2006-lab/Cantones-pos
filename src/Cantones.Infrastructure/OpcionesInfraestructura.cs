#nullable enable
namespace Cantones.Infrastructure;

public sealed class OpcionesInfraestructura
{
    /// <summary>"Sqlite" (base real) o "Memoria" (demostración, se borra al cerrar).</summary>
    public string Persistencia { get; set; } = "Sqlite";
    public string CadenaSqlite { get; set; } = "Data Source=datos/cantones.db";
    public string BaseSistemaAnterior { get; set; } = string.Empty;
    public string CarpetaFotosSistemaAnterior { get; set; } = string.Empty;
    public string CarpetaFotosNueva { get; set; } = string.Empty;
    public string ArchivoMenuInicial { get; set; } = string.Empty;
    /// <summary>Carpeta donde viven la base, las llaves de cifrado y los respaldos.</summary>
    public string CarpetaDatos { get; set; } = "datos";
    /// <summary>True cuando se compiló sin EF Core (modo demostración forzado).</summary>
    public bool SinBaseReal { get; set; }
}
