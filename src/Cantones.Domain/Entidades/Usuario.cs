#nullable enable
namespace Cantones.Domain.Entidades;

public sealed class Usuario
{
    public const int IntentosPermitidos = 5;
    public static readonly TimeSpan TiempoBloqueo = TimeSpan.FromMinutes(5);

    private Usuario() { }

    public Usuario(string nombreUsuario, string nombreCompleto, Rol rol, string hashContrasena)
    {
        if (string.IsNullOrWhiteSpace(nombreUsuario)) throw new ErrorDeNegocio("Falta el nombre de usuario.");
        if (string.IsNullOrWhiteSpace(nombreCompleto)) throw new ErrorDeNegocio("Falta el nombre completo.");
        var limpio = nombreUsuario.Trim().ToLowerInvariant();
        if (limpio.Length < 3 || limpio.Length > 40 || !limpio.All(c => char.IsLetterOrDigit(c) || c is '.' or '_' or '-'))
            throw new ErrorDeNegocio("El usuario debe tener de 3 a 40 letras o números, sin espacios.");
        NombreUsuario = limpio;
        NombreCompleto = nombreCompleto.Trim();
        Rol = rol;
        Permisos = (long)Domain.Permisos.DelRol(rol);
        HashContrasena = hashContrasena;
        Activo = true;
        SelloSeguridad = Guid.NewGuid().ToString("N");
    }

    public int Id { get; private set; }
    public string NombreUsuario { get; private set; } = string.Empty;
    public string NombreCompleto { get; private set; } = string.Empty;
    public Rol Rol { get; private set; }
    public long Permisos { get; private set; }
    public string HashContrasena { get; private set; } = string.Empty;
    public string? HashPin { get; private set; }
    public string? Cargo { get; private set; }
    public string? Telefono { get; private set; }
    public bool Activo { get; private set; }
    public bool DebeCambiarContrasena { get; private set; }
    public int IntentosFallidos { get; private set; }
    public DateTime? BloqueadoHasta { get; private set; }
    public int IntentosPin { get; private set; }
    public DateTime? PinBloqueadoHasta { get; private set; }
    public DateTime CreadoEn { get; private set; }
    public DateTime? UltimoAcceso { get; private set; }
    /// <summary>Cambia cuando cambia la contraseña, los permisos o se desactiva: cierra todas sus sesiones.</summary>
    public string SelloSeguridad { get; private set; } = string.Empty;

    internal void FijarId(int id) => Id = id;

    /// <summary>Permisos efectivos: el administrador nunca ve plata ni vende, aunque su registro viejo lo tuviera; gerente y admin manejan clientes.</summary>
    public Permiso ListaPermisos
    {
        get
        {
            var p = (Permiso)Permisos & Domain.Permisos.Validos;
            if (Rol == Rol.Administrador) p = Domain.Permisos.Administrador; // el administrador siempre tiene todo lo suyo, aunque su registro sea viejo
            if (Rol == Rol.Gerente) p = (p | Permiso.GestionarClientes) & ~(Permiso.VerBitacora | Permiso.VerPanelEnVivo | Permiso.CerrarCaja | Permiso.VerEstadisticas);
            return p;
        }
    }
    public bool Tiene(Permiso p) => Activo && ListaPermisos.HasFlag(p);
    public bool PuedeVender => Tiene(Permiso.CrearVentas);
    public bool TienePin => HashPin is not null;
    public bool EstaBloqueado(DateTime ahora) => BloqueadoHasta is not null && BloqueadoHasta > ahora;

    public void RegistrarIntentoFallido(DateTime ahora) => RegistrarIntentoFallido(ahora, IntentosPermitidos, TiempoBloqueo);

    public void RegistrarIntentoFallido(DateTime ahora, int maximo, TimeSpan bloqueo)
    {
        IntentosFallidos++;
        if (IntentosFallidos < maximo) return;
        BloqueadoHasta = ahora.Add(bloqueo);
        IntentosFallidos = 0;
    }

    public void RegistrarIngreso(DateTime? ahora = null)
    {
        IntentosFallidos = 0;
        BloqueadoHasta = null;
        if (ahora is not null) UltimoAcceso = ahora;
    }

    public void MarcarCreado(DateTime ahora, bool debeCambiar)
    {
        CreadoEn = ahora;
        DebeCambiarContrasena = debeCambiar;
    }

    public void CambiarDatos(string nombreCompleto, string? cargo, string? telefono)
    {
        if (string.IsNullOrWhiteSpace(nombreCompleto)) throw new ErrorDeNegocio("Falta el nombre completo.");
        NombreCompleto = nombreCompleto.Trim();
        Cargo = string.IsNullOrWhiteSpace(cargo) ? null : cargo.Trim();
        Telefono = string.IsNullOrWhiteSpace(telefono) ? null : telefono.Trim();
    }

    public void CambiarRolYPermisos(Rol rol, Permiso permisos)
    {
        Rol = rol;
        Permisos = (long)permisos;
        RenovarSello();
    }

    public void CambiarContrasena(string nuevoHash, bool debeCambiar)
    {
        HashContrasena = nuevoHash;
        DebeCambiarContrasena = debeCambiar;
        BloqueadoHasta = null;
        IntentosFallidos = 0;
        RenovarSello();
    }

    public void DefinirPin(string hashPin)
    {
        HashPin = hashPin;
        IntentosPin = 0;
        PinBloqueadoHasta = null;
    }

    public void CambiarEstado(bool activo)
    {
        Activo = activo;
        RenovarSello();
    }

    public void RenovarSello() => SelloSeguridad = Guid.NewGuid().ToString("N");

    public bool PinBloqueado(DateTime ahora) => PinBloqueadoHasta is not null && PinBloqueadoHasta > ahora;

    public void RegistrarPinFallido(DateTime ahora)
    {
        IntentosPin++;
        if (IntentosPin < 5) return;
        PinBloqueadoHasta = ahora.AddMinutes(10);
        IntentosPin = 0;
    }

    public void RegistrarPinCorrecto() => IntentosPin = 0;
}
