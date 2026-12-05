#nullable enable
using Cantones.Domain;

namespace Cantones.Application.Interfaces;

// Contratos de la Fase 1. Revisar y aprobar a mano antes de cambiarlos (regla de contratos del curso).

/// <summary>Acceso genérico a datos con LINQ. La base real (EF Core) y la de memoria lo implementan igual.</summary>
public interface IDatos
{
    IQueryable<T> Consulta<T>() where T : class;
    void Agregar<T>(T entidad) where T : class;
    void Quitar<T>(T entidad) where T : class;
    Task<List<T>> ListaAsync<T>(IQueryable<T> consulta, CancellationToken ct);
    Task<T?> PrimeroAsync<T>(IQueryable<T> consulta, CancellationToken ct) where T : class;
    Task<int> ContarAsync<T>(IQueryable<T> consulta, CancellationToken ct);
}

/// <summary>Avisa en tiempo real a las pantallas abiertas (caja, cocina, gerente) que algo cambió.</summary>
public interface IEventos
{
    void Publicar(string tema, object? datos = null);
}

/// <summary>Respaldos verificados de la base de datos.</summary>
public interface IServicioRespaldos
{
    Task<InfoRespaldo> CrearAsync(string motivo, CancellationToken ct);
    IReadOnlyList<InfoRespaldo> Listar();
    Task<bool> VerificarAsync(string archivo, CancellationToken ct);
    Task RestaurarAsync(string archivo, CancellationToken ct);
    string Carpeta { get; }
    bool SoportaRestaurar { get; }
}

public sealed record InfoRespaldo(string Archivo, DateTime Fecha, long Bytes, string Sha256, bool Verificado);

/// <summary>Estado técnico del sistema para el panel de Diagnóstico.</summary>
public interface IDiagnosticoSistema
{
    string TipoBaseDatos { get; }
    Task<bool> BaseDisponibleAsync(CancellationToken ct);
    long BytesBase();
    long BytesLibresDisco();
    IReadOnlyList<ErrorTecnico> ErroresRecientes();
}

public sealed record ErrorTecnico(DateTime Fecha, string Ruta, string Mensaje);

/// <summary>Resultado de traer el historial del sistema anterior.</summary>
public sealed record ResultadoImportacion(int Facturas, int FacturasYaEstaban, int Clientes, int Mandados, int Gastos,
    int? PrimeraFactura, int? UltimaFactura, decimal TotalVendido, DateTime? Desde, DateTime? Hasta, string? Aviso = null);

/// <summary>Trae (solo lectura) facturas, clientes, mandados y gastos de la base del sistema en Python.</summary>
public interface IImportadorHistorial
{
    /// <summary>Ruta de la base vieja configurada en appsettings, si existe en esta computadora.</summary>
    string? RutaPredeterminada { get; }
    Task<ResultadoImportacion> ImportarAsync(string rutaBase, CancellationToken ct);
}

/// <summary>Datos de la computadora: impresoras instaladas en Windows y direcciones para entrar desde otros equipos.</summary>
public interface IServicioEquipo
{
    Task<IReadOnlyList<string>> ImpresorasAsync(CancellationToken ct);
    IReadOnlyList<string> DireccionesRed();
    IReadOnlyList<string> CarpetasNubeSugeridas();
}
