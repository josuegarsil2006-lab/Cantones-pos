#nullable enable
using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.Json;
using Cantones.Application.Interfaces;

namespace Cantones.Infrastructure.Sistema;

/// <summary>Lee las impresoras de Windows (con PowerShell, sin instalar nada) y las IP de esta computadora.</summary>
internal sealed class ServicioEquipo : IServicioEquipo
{
    public async Task<IReadOnlyList<string>> ImpresorasAsync(CancellationToken ct)
    {
        if (!OperatingSystem.IsWindows()) return Array.Empty<string>();
        var info = new ProcessStartInfo("powershell", "-NoProfile -NonInteractive -Command \"Get-Printer | Select-Object -ExpandProperty Name | ConvertTo-Json\"")
        {
            RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true,
        };
        try
        {
            using var p = Process.Start(info);
            if (p is null) return Array.Empty<string>();
            var salida = await p.StandardOutput.ReadToEndAsync(ct);
            await p.WaitForExitAsync(ct);
            return Leer(salida);
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or JsonException or InvalidOperationException)
        {
            return Array.Empty<string>();
        }
    }

    private static IReadOnlyList<string> Leer(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return Array.Empty<string>();
        var raiz = JsonDocument.Parse(json).RootElement;
        var nombres = raiz.ValueKind == JsonValueKind.Array ? raiz.EnumerateArray().Select(e => e.GetString() ?? "") : new[] { raiz.GetString() ?? "" };
        return nombres.Where(n => n.Length > 0).OrderBy(n => n).ToList();
    }

    public IReadOnlyList<string> DireccionesRed() => NetworkInterface.GetAllNetworkInterfaces()
        .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
        .SelectMany(n => n.GetIPProperties().UnicastAddresses)
        .Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork)
        .Select(a => a.Address.ToString()).Distinct().ToList();

    /// <summary>Carpetas típicas de Google Drive para escritorio (y OneDrive) que existen en esta computadora.</summary>
    public IReadOnlyList<string> CarpetasNubeSugeridas()
    {
        var casa = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var candidatas = new[]
        {
            @"G:\Mi unidad", @"G:\My Drive", Path.Combine(casa, "Google Drive"), Path.Combine(casa, "Mi unidad"),
            Path.Combine(casa, "My Drive"), Path.Combine(casa, "OneDrive"),
        };
        return candidatas.Where(Directory.Exists).Select(c => Path.Combine(c, "Respaldos Cantones")).ToList();
    }
}
