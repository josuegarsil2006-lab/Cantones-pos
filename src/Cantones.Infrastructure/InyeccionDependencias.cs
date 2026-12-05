#nullable enable
using Cantones.Application.Ajustes;
using Cantones.Application.Interfaces;
using Cantones.Application.Semilla;
using Cantones.Infrastructure.Memoria;
using Cantones.Infrastructure.Seguridad;
using Cantones.Infrastructure.Sistema;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
#if !SIN_EF
using Cantones.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
#endif

namespace Cantones.Infrastructure;

public static class InyeccionDependencias
{
    public static IServiceCollection AgregarInfraestructura(this IServiceCollection s, OpcionesInfraestructura op)
    {
        Directory.CreateDirectory(op.CarpetaDatos);
        s.AddSingleton(op);
        s.AddSingleton<IServicioHash, HashContrasenaIdentity>();
        s.AddSingleton<IReloj, RelojNicaragua>();
        s.AddSingleton<RegistroErrores>();
        s.AddDataProtection().SetApplicationName("CantonesPOS")
            .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(op.CarpetaDatos, "llaves")));
        s.AddScoped<IDiagnosticoSistema, DiagnosticoSistema>();
        s.AddSingleton<IServicioEquipo, ServicioEquipo>();
        s.AddHostedService<RespaldoAutomatico>();
#if SIN_EF
        op.SinBaseReal = true;
        return AgregarMemoria(s);
#else
        return op.Persistencia.Equals("Memoria", StringComparison.OrdinalIgnoreCase) ? AgregarMemoria(s) : AgregarSqlite(s, op);
#endif
    }

    /// <summary>Prepara la base (o el almacén de demostración) antes de atender pedidos.</summary>
    public static async Task PrepararDatosAsync(IServiceProvider servicios, CancellationToken ct)
    {
        using var alcance = servicios.CreateScope();
        var op = alcance.ServiceProvider.GetRequiredService<OpcionesInfraestructura>();
        var almacen = alcance.ServiceProvider.GetService<AlmacenMemoria>();
        if (almacen is not null)
        {
            almacen.Sembrar(MenuInicial.Leer(op.ArchivoMenuInicial));
            return;
        }
#if !SIN_EF
        var db = alcance.ServiceProvider.GetRequiredService<CantonesDbContext>();
        var logger = alcance.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("Cantones.Base");
        await InicializadorBase.PrepararAsync(db, op, alcance.ServiceProvider.GetRequiredService<AlmacenAjustes>(), logger, ct);
#else
        await Task.CompletedTask;
#endif
    }

    private static IServiceCollection AgregarMemoria(IServiceCollection s)
    {
        s.AddSingleton<AlmacenMemoria>();
        s.AddScoped<IUnidadDeTrabajo, UnidadDeTrabajoMemoria>();
        s.AddScoped<IDatos, DatosMemoria>();
        s.AddScoped<IRepositorioProductos, RepositorioProductosMemoria>();
        s.AddScoped<IRepositorioMesas, RepositorioMesasMemoria>();
        s.AddScoped<IRepositorioPedidos, RepositorioPedidosMemoria>();
        s.AddScoped<IRepositorioFacturas, RepositorioFacturasMemoria>();
        s.AddScoped<IRepositorioUsuarios, RepositorioUsuariosMemoria>();
        s.AddSingleton<IServicioRespaldos, RespaldosMemoriaSingleton>();
        s.AddSingleton<IImportadorHistorial, ImportadorNoDisponible>();
        return s;
    }

#if !SIN_EF
    private static IServiceCollection AgregarSqlite(IServiceCollection s, OpcionesInfraestructura op)
    {
        s.AddDbContext<CantonesDbContext>(o => o.UseSqlite(op.CadenaSqlite));
        s.AddScoped<IUnidadDeTrabajo, UnidadDeTrabajoEf>();
        s.AddScoped<IDatos, DatosEf>();
        s.AddScoped<IRepositorioProductos, RepositorioProductosEf>();
        s.AddScoped<IRepositorioMesas, RepositorioMesasEf>();
        s.AddScoped<IRepositorioPedidos, RepositorioPedidosEf>();
        s.AddScoped<IRepositorioFacturas, RepositorioFacturasEf>();
        s.AddScoped<IRepositorioUsuarios, RepositorioUsuariosEf>();
        s.AddSingleton<IServicioRespaldos, RespaldosSqlite>();
        s.AddSingleton<IImportadorHistorial, ImportadorHistorial>();
        return s;
    }
#endif
}

/// <summary>En modo demostración no hay base real donde guardar el historial.</summary>
internal sealed class ImportadorNoDisponible : IImportadorHistorial
{
    public string? RutaPredeterminada => null;

    public Task<ResultadoImportacion> ImportarAsync(string rutaBase, CancellationToken ct) =>
        throw new Domain.ErrorDeNegocio("Traer el historial solo funciona con la base de datos real (no en modo demostración).");
}

/// <summary>Los respaldos de memoria necesitan IDatos (con alcance); se crea uno por operación.</summary>
internal sealed class RespaldosMemoriaSingleton : RespaldosBase
{
    private readonly IServiceScopeFactory _alcances;

    public RespaldosMemoriaSingleton(OpcionesInfraestructura op, AlmacenAjustes ajustes, IServiceScopeFactory alcances) : base(op, ajustes)
        => _alcances = alcances;

    public override bool SoportaRestaurar => false;
    protected override string Extension => ".json";

    protected override async Task CopiarBaseAsync(string destino, CancellationToken ct)
    {
        using var alcance = _alcances.CreateScope();
        var r = new RespaldosMemoria(alcance.ServiceProvider.GetRequiredService<OpcionesInfraestructura>(),
            alcance.ServiceProvider.GetRequiredService<AlmacenAjustes>(), alcance.ServiceProvider.GetRequiredService<IDatos>());
        await r.CopiarAsync(destino, ct);
    }

    protected override Task<bool> VerificarContenidoAsync(string archivo, CancellationToken ct) =>
        Task.FromResult(File.ReadAllText(archivo).Contains("\"facturas\""));

    public override Task RestaurarAsync(string archivo, CancellationToken ct) =>
        throw new Domain.ErrorDeNegocio("En modo demostración no se puede restaurar.");
}

/// <summary>Respaldo automático cada N horas (según Ajustes). Si falla, queda en Diagnóstico y avisa.</summary>
internal sealed class RespaldoAutomatico : BackgroundService
{
    private readonly IServiceProvider _servicios;
    private readonly ILogger<RespaldoAutomatico> _log;
    public static DateTime? UltimoIntento { get; private set; }
    public static string? UltimoError { get; private set; }

    public RespaldoAutomatico(IServiceProvider servicios, ILogger<RespaldoAutomatico> log)
    {
        _servicios = servicios;
        _log = log;
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        await Task.Delay(TimeSpan.FromMinutes(2), ct);
        while (!ct.IsCancellationRequested)
        {
            var ajustes = _servicios.GetRequiredService<AlmacenAjustes>().Respaldos;
            if (ajustes.Automatico && Vencido(ajustes.CadaHoras)) await Respaldar(ct);
            await Task.Delay(TimeSpan.FromMinutes(10), ct);
        }
    }

    private bool Vencido(int horas)
    {
        var ultimo = _servicios.GetRequiredService<IServicioRespaldos>().Listar().FirstOrDefault();
        return ultimo is null || DateTime.Now - ultimo.Fecha > TimeSpan.FromHours(horas);
    }

    private async Task Respaldar(CancellationToken ct)
    {
        UltimoIntento = DateTime.Now;
        try
        {
            await _servicios.GetRequiredService<IServicioRespaldos>().CrearAsync("automatico", ct);
            UltimoError = null;
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            UltimoError = e.Message;
            _servicios.GetRequiredService<RegistroErrores>().Agregar(DateTime.Now, "respaldo automático", e.Message);
            _log.LogError(e, "Falló el respaldo automático");
        }
    }

    public static string Estado() => UltimoError is null ? "OK" : $"Último error: {UltimoError}";
}
