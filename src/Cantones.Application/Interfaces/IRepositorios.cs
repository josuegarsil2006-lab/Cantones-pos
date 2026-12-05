#nullable enable
using Cantones.Domain;
using Cantones.Domain.Entidades;

namespace Cantones.Application.Interfaces;

// CONTRATOS ESCRITOS A MANO. La IA no puede cambiar estas firmas (ver CLAUDE.md, regla 2).

public interface IRepositorioProductos
{
    Task<IReadOnlyList<Producto>> ListarDisponiblesAsync(CancellationToken ct);
    Task<Producto?> ObtenerAsync(int id, CancellationToken ct);
    Task<IReadOnlyList<string>> CategoriasOrdenadasAsync(CancellationToken ct);
}

public interface IRepositorioMesas
{
    Task<IReadOnlyList<Mesa>> ListarAsync(CancellationToken ct);
    Task<bool> ExisteAsync(int numero, CancellationToken ct);
}

public interface IRepositorioPedidos
{
    Task<IReadOnlyList<Pedido>> ListarAbiertosAsync(CancellationToken ct);
    Task<Pedido?> ObtenerAsync(int id, CancellationToken ct);
    Task<Pedido?> ObtenerAbiertoDeMesaAsync(int numeroMesa, CancellationToken ct);
    Task<int> SiguienteNumeroAsync(TipoOrden tipo, DateOnly dia, CancellationToken ct);
    void Agregar(Pedido pedido);
}

public interface IRepositorioFacturas
{
    Task<Factura?> ObtenerAsync(int id, CancellationToken ct);
    Task<IReadOnlyList<Factura>> ListarDelDiaAsync(DateOnly dia, CancellationToken ct);
    void Agregar(Factura factura);
}

public interface IRepositorioUsuarios
{
    Task<Usuario?> BuscarPorNombreAsync(string nombreUsuario, CancellationToken ct);
    Task<Usuario?> ObtenerAsync(int id, CancellationToken ct);
    Task<bool> HayUsuariosAsync(CancellationToken ct);
    void Agregar(Usuario usuario);
}

/// <summary>Guarda todos los cambios de un caso de uso juntos (todo o nada).</summary>
public interface IUnidadDeTrabajo
{
    Task GuardarCambiosAsync(CancellationToken ct);
}
