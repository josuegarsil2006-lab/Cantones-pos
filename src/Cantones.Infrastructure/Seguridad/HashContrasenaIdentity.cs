#nullable enable
using Cantones.Application.Interfaces;
using Microsoft.AspNetCore.Identity;

namespace Cantones.Infrastructure.Seguridad;

/// <summary>Hash de contraseñas con el PasswordHasher de ASP.NET Core Identity (PBKDF2 con sal).</summary>
public sealed class HashContrasenaIdentity : IServicioHash
{
    private static readonly object Dueno = new();
    private readonly PasswordHasher<object> _hasher = new();

    public string Hashear(string contrasena) => _hasher.HashPassword(Dueno, contrasena);

    public bool Verificar(string hash, string contrasena)
    {
        if (string.IsNullOrEmpty(hash)) return false;
        var resultado = _hasher.VerifyHashedPassword(Dueno, hash, contrasena);
        return resultado is PasswordVerificationResult.Success or PasswordVerificationResult.SuccessRehashNeeded;
    }
}

/// <summary>Hora de Nicaragua (UTC-6, sin horario de verano) aunque el servidor esté en otra zona.</summary>
public sealed class RelojNicaragua : IReloj
{
    private static readonly TimeSpan Desfase = TimeSpan.FromHours(-6);
    public DateTime Ahora => DateTime.SpecifyKind(DateTime.UtcNow.Add(Desfase), DateTimeKind.Unspecified);
}
