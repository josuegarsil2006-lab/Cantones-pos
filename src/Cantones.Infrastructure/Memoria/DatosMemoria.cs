#nullable enable
using Cantones.Application.Interfaces;

namespace Cantones.Infrastructure.Memoria;

/// <summary>IDatos para el modo demostración: LINQ sobre listas en memoria (copias para no chocar entre hilos).</summary>
internal sealed class DatosMemoria : IDatos
{
    private readonly AlmacenMemoria _a;
    public DatosMemoria(AlmacenMemoria a) => _a = a;

    public IQueryable<T> Consulta<T>() where T : class
    {
        lock (_a.Candado) return _a.Lista<T>().ToList().AsQueryable();
    }

    public void Agregar<T>(T entidad) where T : class
    {
        lock (_a.Candado) _a.Lista<T>().Add(entidad);
    }

    public void Quitar<T>(T entidad) where T : class
    {
        lock (_a.Candado) _a.Lista<T>().Remove(entidad);
    }

    public Task<List<T>> ListaAsync<T>(IQueryable<T> consulta, CancellationToken ct) => Task.FromResult(consulta.ToList());

    public Task<T?> PrimeroAsync<T>(IQueryable<T> consulta, CancellationToken ct) where T : class => Task.FromResult(consulta.FirstOrDefault());

    public Task<int> ContarAsync<T>(IQueryable<T> consulta, CancellationToken ct) => Task.FromResult(consulta.Count());
}
