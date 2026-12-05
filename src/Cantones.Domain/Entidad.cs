#nullable enable
namespace Cantones.Domain;

/// <summary>Base de las entidades nuevas: un Id que asigna la base de datos.</summary>
public abstract class Entidad
{
    public int Id { get; protected set; }
    internal void FijarId(int id) => Id = id;

    /// <summary>Entidades hijas que se guardan junto a esta (para el almacén de memoria).</summary>
    internal virtual IEnumerable<Entidad> Hijas() => Array.Empty<Entidad>();

    /// <summary>Después de recibir Id: las hijas copian la llave del padre.</summary>
    internal virtual void DespuesDeId() { }
}
