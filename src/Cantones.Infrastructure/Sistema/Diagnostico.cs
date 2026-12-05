#nullable enable
using System.Collections.Concurrent;
using Cantones.Application.Interfaces;

namespace Cantones.Infrastructure.Sistema;

/// <summary>Guarda los últimos errores técnicos (sin datos sensibles) para el panel de Diagnóstico.</summary>
public sealed class RegistroErrores
{
    private readonly ConcurrentQueue<ErrorTecnico> _cola = new();

    public void Agregar(DateTime fecha, string ruta, string mensaje)
    {
        _cola.Enqueue(new ErrorTecnico(fecha, ruta.Length > 120 ? ruta[..120] : ruta, mensaje.Length > 300 ? mensaje[..300] : mensaje));
        while (_cola.Count > 50) _cola.TryDequeue(out _);
    }

    public IReadOnlyList<ErrorTecnico> Lista() => _cola.Reverse().ToList();
}

public sealed class DiagnosticoSistema : IDiagnosticoSistema
{
    private readonly OpcionesInfraestructura _op;
    private readonly RegistroErrores _errores;
    private readonly IDatos _datos;

    public DiagnosticoSistema(OpcionesInfraestructura op, RegistroErrores errores, IDatos datos)
    {
        _op = op;
        _errores = errores;
        _datos = datos;
    }

    public string TipoBaseDatos => _op.Persistencia.Equals("Memoria", StringComparison.OrdinalIgnoreCase) || _op.SinBaseReal
        ? "Memoria (demostración)" : "SQLite";

    public async Task<bool> BaseDisponibleAsync(CancellationToken ct)
    {
        try
        {
            await _datos.ContarAsync(_datos.Consulta<Domain.Entidades.Usuario>(), ct);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    public long BytesBase()
    {
        var archivo = ArchivoBase(_op.CadenaSqlite);
        return archivo is not null && File.Exists(archivo) ? new FileInfo(archivo).Length : 0;
    }

    public long BytesLibresDisco()
    {
        try
        {
            return new DriveInfo(Path.GetPathRoot(Path.GetFullPath(_op.CarpetaDatos)) ?? "/").AvailableFreeSpace;
        }
        catch (Exception)
        {
            return 0;
        }
    }

    public IReadOnlyList<ErrorTecnico> ErroresRecientes() => _errores.Lista();

    public static string? ArchivoBase(string cadena)
    {
        var parte = cadena.Split(';').Select(p => p.Trim()).FirstOrDefault(p => p.StartsWith("Data Source=", StringComparison.OrdinalIgnoreCase));
        return parte?["Data Source=".Length..];
    }
}
