#nullable enable
using System.Security.Cryptography;
using System.Text.Json;
using Cantones.Application.Ajustes;
using Cantones.Application.Interfaces;

namespace Cantones.Infrastructure.Sistema;

/// <summary>Parte común: carpeta, retención, copia externa y huella SHA-256 de cada respaldo.</summary>
public abstract class RespaldosBase : IServicioRespaldos
{
    private static readonly SemaphoreSlim Turno = new(1, 1);
    private readonly AlmacenAjustes _ajustes;

    protected RespaldosBase(OpcionesInfraestructura op, AlmacenAjustes ajustes)
    {
        _ajustes = ajustes;
        Carpeta = Path.GetFullPath(Path.Combine(op.CarpetaDatos, "respaldos"));
        Directory.CreateDirectory(Carpeta);
    }

    public string Carpeta { get; }
    public abstract bool SoportaRestaurar { get; }
    protected abstract string Extension { get; }
    protected abstract Task CopiarBaseAsync(string destino, CancellationToken ct);
    protected abstract Task<bool> VerificarContenidoAsync(string archivo, CancellationToken ct);
    public abstract Task RestaurarAsync(string archivo, CancellationToken ct);

    public async Task<InfoRespaldo> CrearAsync(string motivo, CancellationToken ct)
    {
        await Turno.WaitAsync(ct);
        try
        {
            var nombre = $"cantones-{DateTime.Now:yyyyMMdd-HHmmss}-{Limpiar(motivo)}{Extension}";
            var destino = Path.Combine(Carpeta, nombre);
            await CopiarBaseAsync(destino, ct);
            var verificado = await VerificarContenidoAsync(destino, ct);
            var sha = await HuellaAsync(destino, ct);
            await File.WriteAllTextAsync(destino + ".sha256", sha, ct);
            CopiarExterno(destino);
            AplicarRetencion();
            return new InfoRespaldo(nombre, File.GetLastWriteTime(destino), new FileInfo(destino).Length, sha, verificado);
        }
        finally
        {
            Turno.Release();
        }
    }

    public IReadOnlyList<InfoRespaldo> Listar() => Directory.GetFiles(Carpeta, "cantones-*" + Extension)
        .Select(f => new FileInfo(f)).OrderByDescending(f => f.LastWriteTime)
        .Select(f => new InfoRespaldo(f.Name, f.LastWriteTime, f.Length, LeerHuella(f.FullName), File.Exists(f.FullName + ".sha256"))).ToList();

    /// <summary>Compara la huella guardada y revisa que el archivo se pueda leer.</summary>
    public async Task<bool> VerificarAsync(string archivo, CancellationToken ct)
    {
        var ruta = Ruta(archivo);
        var guardada = LeerHuella(ruta);
        return guardada.Length > 0 && guardada == await HuellaAsync(ruta, ct) && await VerificarContenidoAsync(ruta, ct);
    }

    /// <summary>Solo nombres de esta carpeta: evita que alguien pida "../../windows/…".</summary>
    protected string Ruta(string archivo)
    {
        var nombre = Path.GetFileName(archivo ?? "");
        if (nombre.Length == 0 || nombre != archivo || !nombre.StartsWith("cantones-") || !nombre.EndsWith(Extension))
            throw new Domain.ErrorDeNegocio("Ese respaldo no existe.");
        var ruta = Path.Combine(Carpeta, nombre);
        if (!File.Exists(ruta)) throw new Domain.ErrorDeNegocio("Ese respaldo no existe.");
        return ruta;
    }

    /// <summary>Copia el respaldo a la carpeta de la nube (Drive/OneDrive). Si falla, el respaldo local igual queda guardado.</summary>
    private void CopiarExterno(string archivo)
    {
        var externa = _ajustes.Respaldos.CarpetaExterna;
        if (string.IsNullOrWhiteSpace(externa)) return;
        try
        {
            Directory.CreateDirectory(externa);
            File.Copy(archivo, Path.Combine(externa, Path.GetFileName(archivo)), overwrite: true);
            if (File.Exists(archivo + ".sha256"))
                File.Copy(archivo + ".sha256", Path.Combine(externa, Path.GetFileName(archivo) + ".sha256"), overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            // La nube no está disponible (sin disco, sin permiso): no se pierde el respaldo local.
        }
    }

    private void AplicarRetencion()
    {
        foreach (var viejo in Directory.GetFiles(Carpeta, "cantones-*" + Extension).OrderByDescending(f => f).Skip(_ajustes.Respaldos.CopiasConservadas))
        {
            File.Delete(viejo);
            if (File.Exists(viejo + ".sha256")) File.Delete(viejo + ".sha256");
        }
    }

    protected static async Task<string> HuellaAsync(string ruta, CancellationToken ct)
    {
        await using var s = File.OpenRead(ruta);
        return Convert.ToHexString(await SHA256.HashDataAsync(s, ct));
    }

    private static string LeerHuella(string ruta) => File.Exists(ruta + ".sha256") ? File.ReadAllText(ruta + ".sha256").Trim() : "";

    private static string Limpiar(string m) => new string((m ?? "manual").Where(char.IsLetterOrDigit).Take(20).ToArray()).ToLowerInvariant();
}

/// <summary>Modo demostración: guarda una foto en JSON de lo que hay en memoria (no se puede restaurar).</summary>
public sealed class RespaldosMemoria : RespaldosBase
{
    private readonly IDatos _datos;

    public RespaldosMemoria(OpcionesInfraestructura op, AlmacenAjustes ajustes, IDatos datos) : base(op, ajustes) => _datos = datos;

    public override bool SoportaRestaurar => false;
    protected override string Extension => ".json";

    protected override Task CopiarBaseAsync(string destino, CancellationToken ct) => CopiarAsync(destino, ct);

    internal async Task CopiarAsync(string destino, CancellationToken ct)
    {
        var resumen = new
        {
            modo = "demostracion",
            facturas = await _datos.ContarAsync(_datos.Consulta<Domain.Entidades.Factura>(), ct),
            pedidos = await _datos.ContarAsync(_datos.Consulta<Domain.Entidades.Pedido>(), ct),
            usuarios = await _datos.ContarAsync(_datos.Consulta<Domain.Entidades.Usuario>(), ct),
        };
        await File.WriteAllTextAsync(destino, JsonSerializer.Serialize(resumen), ct);
    }

    protected override Task<bool> VerificarContenidoAsync(string archivo, CancellationToken ct) =>
        Task.FromResult(JsonDocument.Parse(File.ReadAllText(archivo)).RootElement.TryGetProperty("facturas", out _));

    public override Task RestaurarAsync(string archivo, CancellationToken ct) =>
        throw new Domain.ErrorDeNegocio("En modo demostración no se puede restaurar.");
}
