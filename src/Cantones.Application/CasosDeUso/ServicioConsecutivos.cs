#nullable enable
using Cantones.Application.Interfaces;
using Cantones.Domain.Entidades;

namespace Cantones.Application.CasosDeUso;

/// <summary>Números que nunca se repiten aunque dos cajas pidan al mismo tiempo (reintenta si hay choque).</summary>
public sealed class ServicioConsecutivos
{
    private static readonly SemaphoreSlim Turno = new(1, 1);
    private readonly IDatos _datos;
    private readonly IUnidadDeTrabajo _uow;

    public ServicioConsecutivos(IDatos datos, IUnidadDeTrabajo uow)
    {
        _datos = datos;
        _uow = uow;
    }

    public async Task<int> SiguienteAsync(string clave, CancellationToken ct)
    {
        await Turno.WaitAsync(ct);
        try
        {
            var c = await _datos.PrimeroAsync(_datos.Consulta<Consecutivo>().Where(x => x.Clave == clave), ct);
            if (c is null)
            {
                c = new Consecutivo(clave);
                _datos.Agregar(c);
            }
            var n = c.Siguiente();
            await _uow.GuardarCambiosAsync(ct);
            return n;
        }
        finally
        {
            Turno.Release();
        }
    }
}
