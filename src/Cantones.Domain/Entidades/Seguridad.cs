#nullable enable
using System.Security.Cryptography;
using System.Text;

namespace Cantones.Domain.Entidades;

/// <summary>Una sesión abierta en un equipo. Se revisa en cada petición: si se cierra, el equipo sale al instante.</summary>
public sealed class SesionUsuario : Entidad
{
    private SesionUsuario() { }

    public SesionUsuario(int usuarioId, string nombreUsuario, string ip, string agente, DateTime ahora)
    {
        Token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        UsuarioId = usuarioId;
        NombreUsuario = nombreUsuario;
        Ip = Recortar(ip, 64);
        Agente = Recortar(agente, 300);
        Inicio = ahora;
        UltimaActividad = ahora;
    }

    public string Token { get; private set; } = string.Empty;
    public int UsuarioId { get; private set; }
    public string NombreUsuario { get; private set; } = string.Empty;
    public string Ip { get; private set; } = string.Empty;
    public string Agente { get; private set; } = string.Empty;
    public string? Equipo { get; private set; }
    public string? Modulo { get; private set; }
    public DateTime Inicio { get; private set; }
    public DateTime UltimaActividad { get; private set; }
    public DateTime? CerradaEn { get; private set; }
    public string? MotivoCierre { get; private set; }
    public bool Activa => CerradaEn is null;

    public void Tocar(DateTime ahora, string? modulo, string? equipo)
    {
        UltimaActividad = ahora;
        if (!string.IsNullOrWhiteSpace(modulo)) Modulo = Recortar(modulo, 40);
        if (!string.IsNullOrWhiteSpace(equipo)) Equipo = Recortar(equipo, 60);
    }

    public void Cerrar(DateTime ahora, string motivo)
    {
        if (CerradaEn is not null) return;
        CerradaEn = ahora;
        MotivoCierre = Recortar(motivo, 120);
    }

    private static string Recortar(string? t, int max) => (t ?? "").Length <= max ? t ?? "" : t![..max];
}

public enum NivelAuditoria { Info = 1, Advertencia = 2, Critico = 3 }

/// <summary>
/// Registro de la bitácora. Cada registro guarda la huella (SHA-256) del anterior: si alguien borra o cambia
/// un registro directo en la base de datos, la cadena se rompe y el diagnóstico lo detecta.
/// </summary>
public sealed class RegistroAuditoria : Entidad
{
    private RegistroAuditoria() { }

    public DateTime Fecha { get; private set; }
    public int? UsuarioId { get; private set; }
    public string Usuario { get; private set; } = string.Empty;
    public string Modulo { get; private set; } = string.Empty;
    public string Accion { get; private set; } = string.Empty;
    public string Descripcion { get; private set; } = string.Empty;
    public string? Detalle { get; private set; }
    public string Ip { get; private set; } = string.Empty;
    public NivelAuditoria Nivel { get; private set; }
    public string HashAnterior { get; private set; } = string.Empty;
    public string Hash { get; private set; } = string.Empty;

    public static RegistroAuditoria Crear(DateTime fecha, int? usuarioId, string usuario, string modulo, string accion,
        string descripcion, string? detalle, string ip, NivelAuditoria nivel, string hashAnterior)
    {
        var r = new RegistroAuditoria
        {
            Fecha = fecha, UsuarioId = usuarioId, Usuario = usuario, Modulo = modulo, Accion = accion,
            Descripcion = descripcion, Detalle = detalle, Ip = ip, Nivel = nivel, HashAnterior = hashAnterior,
        };
        r.Hash = r.CalcularHash();
        return r;
    }

    public string CalcularHash()
    {
        var texto = string.Join("|", Fecha.ToString("O"), UsuarioId, Usuario, Modulo, Accion, Descripcion, Detalle, Ip,
            (int)Nivel, HashAnterior);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(texto)));
    }
}

/// <summary>Una sección del Centro de Ajustes guardada como JSON (negocio, ventas, seguridad…).</summary>
public sealed class SeccionAjustes : Entidad
{
    private SeccionAjustes() { }

    public SeccionAjustes(string clave, string json, DateTime ahora, string usuario)
    {
        Clave = clave;
        Actualizar(json, ahora, usuario);
    }

    public string Clave { get; private set; } = string.Empty;
    public string Json { get; private set; } = "{}";
    public DateTime ActualizadoEn { get; private set; }
    public string ActualizadoPor { get; private set; } = string.Empty;

    public void Actualizar(string json, DateTime ahora, string usuario)
    {
        Json = json;
        ActualizadoEn = ahora;
        ActualizadoPor = usuario;
    }
}

/// <summary>Contador seguro (pedidos del día, etc.). Nunca repite número aunque se cancele un pedido.</summary>
public sealed class Consecutivo : Entidad
{
    private Consecutivo() { }
    public Consecutivo(string clave) => Clave = clave;

    public string Clave { get; private set; } = string.Empty;
    public int Valor { get; private set; }
    /// <summary>Control de concurrencia: si dos cajas piden número a la vez, una reintenta.</summary>
    public int Version { get; private set; }

    public int Siguiente()
    {
        Valor++;
        Version++;
        return Valor;
    }
}
