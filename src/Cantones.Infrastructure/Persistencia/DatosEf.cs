#nullable enable
using Cantones.Application.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Cantones.Infrastructure.Persistencia;

/// <summary>IDatos con EF Core: las consultas LINQ se traducen a SQL parametrizado (sin texto SQL a mano).</summary>
internal sealed class DatosEf : IDatos
{
    private readonly CantonesDbContext _db;
    public DatosEf(CantonesDbContext db) => _db = db;

    public IQueryable<T> Consulta<T>() where T : class => _db.Set<T>();
    public void Agregar<T>(T entidad) where T : class => _db.Set<T>().Add(entidad);
    public void Quitar<T>(T entidad) where T : class => _db.Set<T>().Remove(entidad);
    public Task<List<T>> ListaAsync<T>(IQueryable<T> consulta, CancellationToken ct) => consulta.ToListAsync(ct);
    public Task<T?> PrimeroAsync<T>(IQueryable<T> consulta, CancellationToken ct) where T : class => consulta.FirstOrDefaultAsync(ct);
    public Task<int> ContarAsync<T>(IQueryable<T> consulta, CancellationToken ct) => consulta.CountAsync(ct);
}
