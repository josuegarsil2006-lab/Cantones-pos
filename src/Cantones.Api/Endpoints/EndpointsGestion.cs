#nullable enable
using Cantones.Api.Seguridad;
using Cantones.Application.Administracion;
using Cantones.Application.Ajustes;
using Cantones.Application.CasosDeUso;
using Cantones.Application.Interfaces;
using Cantones.Application.Seguridad;
using Cantones.Domain;
using Cantones.Domain.Entidades;
using Cantones.Infrastructure;

namespace Cantones.Api.Endpoints;

public sealed record DisponibleCmd(bool Disponible);
public sealed record OrdenCmd(IReadOnlyList<int> Ids);
public sealed record ImportarCmd(bool UsarPredeterminada);

/// <summary>Secciones del sistema anterior: productos, clientes, fiados, mandados, gastos, cierre, reportes, mandado a cocina, red e impresoras.</summary>
public static class EndpointsGestion
{
    private const long MaxFoto = 4 * 1024 * 1024;
    private const long MaxBase = 1024L * 1024 * 1024;

    public static void Mapear(WebApplication app)
    {
        var g = app.MapGroup("/api").RequireAuthorization();
        MapearProductos(g.MapGroup("/productos").Requiere(Permiso.ModificarProductos));
        MapearClientes(g.MapGroup("/clientes"));
        MapearFiadosYMandados(g);
        MapearCaja(g);
        g.MapGet("/reportes", (DateTime desde, DateTime hasta, ServicioReportes s, HttpContext ctx, CancellationToken ct) =>
            s.GenerarAsync(desde, hasta, ctx.Contexto(), ct));
        g.MapGet("/mandado-cocina", (DateTime? desde, DateTime? hasta, ServicioMandadoCocina s, HttpContext ctx, CancellationToken ct) =>
            s.ConsultarAsync(desde, hasta, ctx.Contexto(), ct));
        g.MapDelete("/mandado-cocina/{id:int}", async (int id, ServicioMandadoCocina s, HttpContext ctx, CancellationToken ct) =>
        {
            await s.EliminarAsync(id, ctx.Contexto(), ct);
            return Results.NoContent();
        });
        MapearEquipo(g.MapGroup("/equipo").Requiere(Permiso.ConfigurarSistema));
    }

    private static void MapearProductos(RouteGroupBuilder g)
    {
        g.MapGet("", (ServicioProductos s, HttpContext ctx, CancellationToken ct) => s.CatalogoAsync(ctx.Contexto(), ct));
        g.MapPost("", (ProductoCmd cmd, ServicioProductos s, HttpContext ctx, CancellationToken ct) => s.GuardarAsync(null, cmd, ctx.Contexto(), ct));
        g.MapPut("/{id:int}", (int id, ProductoCmd cmd, ServicioProductos s, HttpContext ctx, CancellationToken ct) => s.GuardarAsync(id, cmd, ctx.Contexto(), ct));
        g.MapPost("/{id:int}/disponible", (int id, DisponibleCmd cmd, ServicioProductos s, HttpContext ctx, CancellationToken ct) =>
            s.DisponibleAsync(id, cmd.Disponible, ctx.Contexto(), ct));
        g.MapPost("/{id:int}/foto", SubirFotoAsync).DisableAntiforgery();
        g.MapDelete("/{id:int}/foto", (int id, ServicioProductos s, HttpContext ctx, CancellationToken ct) => s.FotoAsync(id, null, ctx.Contexto(), ct));
        g.MapDelete("/{id:int}", async (int id, ServicioProductos s, HttpContext ctx, CancellationToken ct) =>
        {
            await s.EliminarAsync(id, ctx.Contexto(), ct);
            return Results.NoContent();
        });
        g.MapPost("/categorias", (CategoriaCmd cmd, ServicioProductos s, HttpContext ctx, CancellationToken ct) => s.CrearCategoriaAsync(cmd, ctx.Contexto(), ct));
        g.MapPut("/categorias/{id:int}", async (int id, CategoriaCmd cmd, ServicioProductos s, HttpContext ctx, CancellationToken ct) =>
        {
            await s.RenombrarCategoriaAsync(id, cmd, ctx.Contexto(), ct);
            return Results.NoContent();
        });
        g.MapPost("/categorias/orden", async (OrdenCmd cmd, ServicioProductos s, HttpContext ctx, CancellationToken ct) =>
        {
            await s.OrdenarCategoriasAsync(cmd.Ids ?? Array.Empty<int>(), ctx.Contexto(), ct);
            return Results.NoContent();
        });
        g.MapDelete("/categorias/{id:int}", async (int id, ServicioProductos s, HttpContext ctx, CancellationToken ct) =>
        {
            await s.EliminarCategoriaAsync(id, ctx.Contexto(), ct);
            return Results.NoContent();
        });
    }

    /// <summary>Foto del plato: solo JPG, PNG o WEBP reales (se revisan los primeros bytes), máximo 4 MB, nombre nuevo al azar.</summary>
    private static async Task<IResult> SubirFotoAsync(int id, IFormFile archivo, ServicioProductos s, OpcionesInfraestructura op, HttpContext ctx, CancellationToken ct)
    {
        if (archivo.Length is 0 or > MaxFoto) throw new ErrorDeNegocio("La foto debe pesar menos de 4 MB.");
        var cabecera = new byte[12];
        await using (var lectura = archivo.OpenReadStream()) _ = await lectura.ReadAsync(cabecera, ct);
        var extension = TipoImagen(cabecera) ?? throw new ErrorDeNegocio("Subí una foto JPG, PNG o WEBP.");
        Directory.CreateDirectory(op.CarpetaFotosNueva);
        var nombre = $"producto_{id}_{Guid.NewGuid():N}{extension}";
        await using (var destino = File.Create(Path.Combine(op.CarpetaFotosNueva, nombre))) await archivo.CopyToAsync(destino, ct);
        return Results.Ok(await s.FotoAsync(id, $"/fotos_productos/{nombre}", ctx.Contexto(), ct));
    }

    private static string? TipoImagen(byte[] b) =>
        b[0] == 0xFF && b[1] == 0xD8 ? ".jpg" :
        b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47 ? ".png" :
        b[0] == 0x52 && b[1] == 0x49 && b[8] == 0x57 && b[9] == 0x45 ? ".webp" : null;

    private static void MapearClientes(RouteGroupBuilder g)
    {
        g.MapGet("", (string? texto, ServicioClientes s, HttpContext ctx, CancellationToken ct) => s.BuscarAsync(texto, ctx.Contexto(), ct));
        g.MapPost("", (ClienteGuardarCmd cmd, ServicioClientes s, HttpContext ctx, CancellationToken ct) => s.GuardarAsync(null, cmd, ctx.Contexto(), ct));
        g.MapPut("/{id:int}", (int id, ClienteGuardarCmd cmd, ServicioClientes s, HttpContext ctx, CancellationToken ct) => s.GuardarAsync(id, cmd, ctx.Contexto(), ct));
        g.MapDelete("/{id:int}", async (int id, ServicioClientes s, HttpContext ctx, CancellationToken ct) =>
        {
            await s.EliminarAsync(id, ctx.Contexto(), ct);
            return Results.NoContent();
        });
    }

    private static void MapearFiadosYMandados(RouteGroupBuilder g)
    {
        g.MapPost("/pin/verificar", async (PinVerificarCmd? cmd, ServicioAutorizaciones s, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(new { autorizo = await s.ExigirAsync(ctx.Contexto(), Permiso.Mandados, cmd?.Autorizacion?.UsuarioId > 0 ? cmd.Autorizacion : null, "abrir fiados y morosos", ct) }));
        g.MapGet("/fiados", (ServicioFacturas s, HttpContext ctx, CancellationToken ct) => s.FiadosAsync(ctx.Contexto(), ct));
        g.MapPost("/fiados/{id:int}/cobrar", (int id, CobroCmd cmd, ServicioCobro s, HttpContext ctx, CancellationToken ct) =>
            s.CobrarPendienteAsync(id, cmd, ctx.Contexto(), ct));
        var m = g.MapGroup("/mandados");
        m.MapGet("", (bool? todos, ServicioMandados s, HttpContext ctx, CancellationToken ct) => s.ListarAsync(todos == true, ctx.Contexto(), ct));
        m.MapPost("", (MandadoCmd cmd, ServicioMandados s, HttpContext ctx, CancellationToken ct) => s.CrearAsync(cmd, ctx.Contexto(), ct));
        m.MapPost("/{id:int}/sumar", (int id, MandadoCmd cmd, ServicioMandados s, HttpContext ctx, CancellationToken ct) => s.SumarAsync(id, cmd, ctx.Contexto(), ct));
        m.MapPost("/{id:int}/abonar", (int id, MandadoCmd cmd, ServicioMandados s, HttpContext ctx, CancellationToken ct) => s.AbonarAsync(id, cmd, ctx.Contexto(), ct));
        m.MapPost("/{id:int}/pagar", (int id, MandadoCmd cmd, ServicioMandados s, HttpContext ctx, CancellationToken ct) => s.PagarTodoAsync(id, cmd, ctx.Contexto(), ct));
    }

    private static void MapearCaja(RouteGroupBuilder g)
    {
        g.MapGet("/cierre", (DateTime? desde, DateTime? hasta, decimal? fondo, ServicioCierre s, HttpContext ctx, CancellationToken ct) =>
            s.ResumenAsync(desde, hasta, fondo, ctx.Contexto(), ct));
        g.MapPost("/cierre", (CerrarCajaCmd cmd, ServicioCierre s, HttpContext ctx, CancellationToken ct) => s.CerrarAsync(cmd, ctx.Contexto(), ct));
        g.MapGet("/cierre/historial", (ServicioCierre s, HttpContext ctx, CancellationToken ct) => s.HistorialAsync(ctx.Contexto(), ct));
        g.MapGet("/gastos", (DateTime desde, DateTime hasta, ServicioCierre s, HttpContext ctx, CancellationToken ct) =>
            s.ListarGastosAsync(desde.Date, hasta.Date.AddDays(1), ctx.Contexto(), ct));
        g.MapPost("/gastos", (GastoCmd cmd, ServicioCierre s, HttpContext ctx, CancellationToken ct) => s.RegistrarGastoAsync(cmd, ctx.Contexto(), ct));
        g.MapDelete("/gastos/{id:int}", async (int id, ServicioCierre s, HttpContext ctx, CancellationToken ct) =>
        {
            await s.EliminarGastoAsync(id, ctx.Contexto(), ct);
            return Results.NoContent();
        });
    }

    private static void MapearEquipo(RouteGroupBuilder g)
    {
        g.MapGet("", async (IServicioEquipo e, IImportadorHistorial imp, AlmacenAjustes a, HttpContext ctx, CancellationToken ct) => Results.Ok(new
        {
            impresoras = await e.ImpresorasAsync(ct), direcciones = e.DireccionesRed(), puerto = ctx.Request.Host.Port ?? 80,
            nubeSugerida = e.CarpetasNubeSugeridas(), carpetaNube = a.Respaldos.CarpetaExterna,
            baseAnterior = imp.RutaPredeterminada, factura = a.Factura,
        }));
        g.MapPost("/importar", ImportarPredeterminadaAsync);
        g.MapPost("/importar/archivo", ImportarArchivoAsync).DisableAntiforgery()
            .WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(MaxBase));
    }

    private static async Task<IResult> ImportarPredeterminadaAsync(IImportadorHistorial imp, ServicioAuditoria a, HttpContext ctx, CancellationToken ct)
    {
        var ruta = imp.RutaPredeterminada ?? throw new ErrorDeNegocio("No se encontró la base del sistema anterior en esta computadora. Subí el respaldo.");
        return Results.Ok(await ImportarAsync(ruta, imp, a, ctx, ct));
    }

    /// <summary>Respaldo .db del sistema anterior subido desde el navegador: se revisa que sea SQLite y se lee en solo lectura.</summary>
    private static async Task<IResult> ImportarArchivoAsync(IFormFile archivo, IImportadorHistorial imp, OpcionesInfraestructura op, ServicioAuditoria a,
        HttpContext ctx, CancellationToken ct)
    {
        if (archivo.Length is 0 or > MaxBase) throw new ErrorDeNegocio("El archivo está vacío o pesa más de 1 GB.");
        var carpeta = Path.Combine(op.CarpetaDatos, "importaciones");
        Directory.CreateDirectory(carpeta);
        var ruta = Path.Combine(carpeta, $"sistema-anterior-{DateTime.Now:yyyyMMdd-HHmmss}.db");
        await using (var destino = File.Create(ruta)) await archivo.CopyToAsync(destino, ct);
        var cabecera = new byte[16];
        await using (var leer = File.OpenRead(ruta)) _ = await leer.ReadAsync(cabecera, ct);
        if (System.Text.Encoding.ASCII.GetString(cabecera, 0, 15) != "SQLite format 3")
        {
            File.Delete(ruta);
            throw new ErrorDeNegocio("Ese archivo no es una base de datos del sistema anterior (.db).");
        }
        return Results.Ok(await ImportarAsync(ruta, imp, a, ctx, ct));
    }

    private static async Task<ResultadoImportacion> ImportarAsync(string ruta, IImportadorHistorial imp, ServicioAuditoria a, HttpContext ctx, CancellationToken ct)
    {
        var r = await imp.ImportarAsync(ruta, ct);
        await a.RegistrarAsync(ctx.Contexto(), "Sistema", "Traer historial",
            $"{r.Facturas} facturas nuevas ({r.FacturasYaEstaban} ya estaban), {r.Clientes} clientes, {r.Mandados} mandados, {r.Gastos} gastos",
            $"Archivo: {Path.GetFileName(ruta)} · facturas {r.PrimeraFactura}–{r.UltimaFactura}", NivelAuditoria.Advertencia, ct);
        return r;
    }
}

/// <summary>Cuerpo de la verificación del PIN de gerencia: el diálogo de PIN lo completa y reintenta.</summary>
public sealed record PinVerificarCmd(AutorizacionCmd? Autorizacion);
