#nullable enable
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Cantones.Api.Endpoints;
using Cantones.Api.Seguridad;
using Cantones.Application;
using Cantones.Application.Ajustes;
using Cantones.Application.Administracion;
using Cantones.Application.CasosDeUso;
using Cantones.Application.Documentos;
using Cantones.Application.Interfaces;
using Cantones.Application.Pagos;
using Cantones.Application.Panel;
using Cantones.Application.Seguridad;
using Cantones.Infrastructure;
using Microsoft.AspNetCore.HttpOverrides;

var builder = WebApplication.CreateBuilder(args);
ConfigurarServicios(builder);
var app = builder.Build();
ConfigurarTuberia(app);
await InyeccionDependencias.PrepararDatosAsync(app.Services, CancellationToken.None);
using (var alcance = app.Services.CreateScope())
    await alcance.ServiceProvider.GetRequiredService<ServicioAjustes>().CargarAsync(CancellationToken.None);
app.Run();

static void ConfigurarServicios(WebApplicationBuilder b)
{
    var negocio = b.Configuration.GetSection("Negocio").Get<DatosNegocio>() ?? new DatosNegocio();
    b.Services.AddSingleton(new AlmacenAjustes(negocio));
    b.Services.AddScoped(sp => sp.GetRequiredService<AlmacenAjustes>().DatosFactura());
    b.Services.AgregarInfraestructura(LeerOpciones(b));
    b.Services.AddSingleton<EventosEnVivo>();
    b.Services.AddSingleton<IEventos>(sp => sp.GetRequiredService<EventosEnVivo>());
    foreach (var e in new IEstrategiaPago[] { new PagoEfectivoCordobas(), new PagoEfectivoDolares(), new PagoTransferencia(), new PagoTarjeta() })
        b.Services.AddSingleton<IEstrategiaPago>(e);
    b.Services.AddSingleton<IFabricaEstrategiasPago, FabricaEstrategiasPago>();
    b.Services.AddSingleton<IFabricaDocumentos, FabricaDocumentos>();
    foreach (var t in new[] { typeof(ServicioMenu), typeof(ServicioPedidos), typeof(ServicioCobro), typeof(ServicioCocina),
                 typeof(ServicioFacturas), typeof(ServicioAutenticacion), typeof(ServicioAuditoria), typeof(ServicioSesiones),
                 typeof(ServicioAutorizaciones), typeof(ServicioUsuarios), typeof(ServicioAjustes), typeof(ServicioProductos), typeof(ServicioClientes),
                 typeof(ServicioMandados), typeof(ServicioCierre), typeof(ServicioReportes), typeof(ServicioMandadoCocina),
                 typeof(ServicioCuentas), typeof(ServicioConsecutivos), typeof(ServicioInicio) })
        b.Services.AddScoped(t);
    b.Services.AddMemoryCache();
    b.Services.Configure<Microsoft.AspNetCore.Http.Features.FormOptions>(o => o.MultipartBodyLengthLimit = 1024L * 1024 * 1024);
    b.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
    ConfigurarSeguridad(b);
}

static OpcionesInfraestructura LeerOpciones(WebApplicationBuilder b)
{
    var op = b.Configuration.GetSection("Infraestructura").Get<OpcionesInfraestructura>() ?? new OpcionesInfraestructura();
    string Ruta(string r) => string.IsNullOrWhiteSpace(r) ? r : Path.GetFullPath(Path.Combine(b.Environment.ContentRootPath, r));
    op.BaseSistemaAnterior = Ruta(op.BaseSistemaAnterior);
    op.CarpetaFotosSistemaAnterior = Ruta(op.CarpetaFotosSistemaAnterior);
    op.CarpetaFotosNueva = Ruta(op.CarpetaFotosNueva);
    op.ArchivoMenuInicial = Ruta(op.ArchivoMenuInicial);
    op.CarpetaDatos = Ruta(string.IsNullOrWhiteSpace(op.CarpetaDatos) ? "datos" : op.CarpetaDatos);
    Directory.CreateDirectory(op.CarpetaDatos);
    op.CadenaSqlite = op.CadenaSqlite.Replace("Data Source=datos/", $"Data Source={op.CarpetaDatos}/");
    return op;
}

static void ConfigurarSeguridad(WebApplicationBuilder b)
{
    var horas = b.Configuration.GetValue("Seguridad:HorasCookie", 12);
    b.Services.AddAuthentication(Sesion.Esquema).AddCookie(Sesion.Esquema, o =>
    {
        o.Cookie.Name = "cantones_sesion";
        o.Cookie.HttpOnly = true;
        o.Cookie.SameSite = SameSiteMode.Strict;
        o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        o.ExpireTimeSpan = TimeSpan.FromHours(horas);
        o.SlidingExpiration = true;
        o.Events.OnRedirectToLogin = c => { c.Response.StatusCode = 401; return Task.CompletedTask; };
        o.Events.OnRedirectToAccessDenied = c => { c.Response.StatusCode = 403; return Task.CompletedTask; };
    });
    b.Services.AddAuthorization();
    b.Services.AddRateLimiter(o =>
    {
        o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        o.AddPolicy("login", ctx => RateLimitPartition.GetFixedWindowLimiter(ctx.Ip(),
            _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) }));
        o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx => RateLimitPartition.GetFixedWindowLimiter(ctx.Ip(),
            _ => new FixedWindowRateLimiterOptions { PermitLimit = 600, Window = TimeSpan.FromMinutes(1) }));
    });
    if (b.Configuration.GetValue("Seguridad:ConfiarEnProxy", false))
        b.Services.Configure<ForwardedHeadersOptions>(o =>
        {
            o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            o.KnownProxies.Clear();
            o.KnownProxies.Add(System.Net.IPAddress.Loopback);
            o.KnownProxies.Add(System.Net.IPAddress.IPv6Loopback);
        });
}

static void ConfigurarTuberia(WebApplication app)
{
    if (app.Configuration.GetValue("Seguridad:ConfiarEnProxy", false)) app.UseForwardedHeaders();
    app.UseMiddleware<EncabezadosSeguridad>();
    app.UseMiddleware<ManejadorErrores>();
    app.UseMiddleware<ProteccionCsrf>();
    app.UseDefaultFiles(new DefaultFilesOptions { DefaultFileNames = { "login.html" } });
    // Siempre revisar si hay versión nueva de la pantalla: así nunca queda una mezcla de archivos viejos y nuevos.
    app.UseStaticFiles(new StaticFileOptions { OnPrepareResponse = c => c.Context.Response.Headers.CacheControl = "no-cache" });
    app.UseRateLimiter();
    app.UseAuthentication();
    app.UseMiddleware<ValidarSesion>();
    app.UseAuthorization();
    EndpointsAutenticacion.Mapear(app);
    EndpointsCaja.Mapear(app);
    EndpointsAdministracion.Mapear(app);
    EndpointsGestion.Mapear(app);
}

public partial class Program
{
    public static readonly DateTime Inicio = DateTime.Now;
}
