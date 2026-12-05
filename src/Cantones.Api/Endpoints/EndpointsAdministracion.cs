#nullable enable
using System.Text.Json;
using Cantones.Api.Seguridad;
using Cantones.Application.Ajustes;
using Cantones.Application.CasosDeUso;
using Cantones.Application.Interfaces;
using Cantones.Application.Panel;
using Cantones.Application.Seguridad;
using Cantones.Domain;
using Cantones.Domain.Entidades;

namespace Cantones.Api.Endpoints;

public sealed record CambiarEstadoCmd(bool Activo);
public sealed record ContrasenaTemporalCmd(string Contrasena);
public sealed record RespaldoCmd(string Archivo, string Confirmacion);

/// <summary>Panel de Gerente y Administrador: inicio, facturas, caja, usuarios, bitácora, ajustes y sistema.</summary>
public static class EndpointsAdministracion
{
    public static void Mapear(WebApplication app)
    {
        var g = app.MapGroup("/api").RequireAuthorization();
        g.MapGet("/panel/pedidos", (ServicioPedidos s, CancellationToken ct) => s.ListarAbiertosAsync(ct)).Requiere(Permiso.VerPanelEnVivo);
        g.MapGet("/inicio", (ServicioInicio s, HttpContext ctx, CancellationToken ct) => s.ObtenerAsync(ctx.Contexto(), ct));
        g.MapGet("/eventos", (EventosEnVivo e, HttpContext ctx) => e.EscucharAsync(ctx, ctx.RequestAborted));
        g.MapGet("/autorizadores/{permiso}", (string permiso, ServicioAutorizaciones s, CancellationToken ct) =>
            Enum.TryParse<Permiso>(permiso, out var p) ? s.AutorizadoresAsync(p, ct) : throw new ErrorDeNegocio("Permiso desconocido."));
        MapearFacturas(g.MapGroup("/facturas"));
        MapearUsuarios(g);
        MapearAjustes(g.MapGroup("/ajustes"));
        MapearSistema(g.MapGroup("/sistema"));
    }

    private static void MapearFacturas(RouteGroupBuilder g)
    {
        g.MapGet("/hoy", (ServicioFacturas s, CancellationToken ct) => s.DeHoyAsync(ct)).RequiereAlguno(Permiso.VerVentas, Permiso.VerPanelEnVivo);
        g.MapGet("", ([AsParameters] FiltroFacturas f, ServicioFacturas s, HttpContext ctx, CancellationToken ct) => s.BuscarAsync(f, ctx.Contexto(), ct));
        g.MapGet("/{id:int}", (int id, ServicioFacturas s, HttpContext ctx, CancellationToken ct) => s.DetalleAsync(id, ctx.Contexto(), ct));
        g.MapGet("/{id:int}/ticket", (int id, bool? reimpresion, ServicioFacturas s, HttpContext ctx, CancellationToken ct) =>
            s.TicketAsync(id, reimpresion == true, ctx.Contexto(), ct)).RequiereAlguno(Permiso.CrearVentas, Permiso.ReimprimirFacturas);
        g.MapGet("/{id:int}/entrega", (int id, ServicioFacturas s, HttpContext ctx, CancellationToken ct) => s.HojaEntregaAsync(id, ctx.Contexto(), ct))
            .RequiereAlguno(Permiso.CrearVentas, Permiso.ReimprimirFacturas);
        g.MapPost("/{id:int}/anular", (int id, AnularFacturaCmd cmd, ServicioFacturas s, HttpContext ctx, CancellationToken ct) =>
            s.AnularAsync(id, cmd, ctx.Contexto(), ct));
    }

    private static void MapearUsuarios(RouteGroupBuilder g)
    {
        var u = g.MapGroup("/usuarios");
        u.MapGet("", (ServicioUsuarios s, HttpContext ctx, CancellationToken ct) => s.ListarAsync(ctx.Contexto(), ct));
        u.MapGet("/permisos", () => ServicioUsuarios.CatalogoPermisos()).Requiere(Permiso.GestionarUsuarios);
        u.MapPost("", (CrearUsuarioCmd cmd, ServicioUsuarios s, HttpContext ctx, CancellationToken ct) => s.CrearAsync(cmd, ctx.Contexto(), ct));
        u.MapPut("/{id:int}", (int id, EditarUsuarioCmd cmd, ServicioUsuarios s, HttpContext ctx, CancellationToken ct) => s.EditarAsync(id, cmd, ctx.Contexto(), ct));
        u.MapPost("/{id:int}/estado", async (int id, CambiarEstadoCmd cmd, ServicioUsuarios s, HttpContext ctx, CancellationToken ct) =>
        {
            await s.CambiarEstadoAsync(id, cmd.Activo, ctx.Contexto(), ct);
            return Results.Ok(new { ok = true });
        });
        u.MapPost("/{id:int}/contrasena", async (int id, ContrasenaTemporalCmd cmd, ServicioUsuarios s, HttpContext ctx, CancellationToken ct) =>
        {
            await s.RestablecerContrasenaAsync(id, cmd.Contrasena, ctx.Contexto(), ct);
            return Results.Ok(new { ok = true });
        });
        u.MapPost("/{id:int}/pin", async (int id, PinCmd cmd, ServicioUsuarios s, HttpContext ctx, CancellationToken ct) =>
        {
            await s.DefinirPinAsync(id, cmd.Pin, ctx.Contexto(), ct);
            return Results.Ok(new { ok = true });
        });
        var a = g.MapGroup("/actividad");
        a.MapGet("/sesiones", (ServicioSesiones s, HttpContext ctx, CancellationToken ct) => s.ActivasAsync(ctx.Contexto(), ct));
        a.MapGet("/intentos", (ServicioSesiones s, HttpContext ctx, CancellationToken ct) => s.IntentosFallidosAsync(ctx.Contexto(), ct));
        a.MapPost("/sesiones/{id:int}/cerrar", async (int id, ServicioSesiones s, HttpContext ctx, CancellationToken ct) =>
        {
            await s.CerrarAsync(id, ctx.Contexto(), ct);
            return Results.Ok(new { ok = true });
        });
        g.MapGet("/bitacora", ([AsParameters] FiltroBitacora f, ServicioAuditoria s, HttpContext ctx, CancellationToken ct) => s.BuscarAsync(f, ctx.Contexto(), ct));
        g.MapGet("/bitacora/modulos", (ServicioAuditoria s, CancellationToken ct) => s.ModulosAsync(ct)).Requiere(Permiso.VerBitacora);
        g.MapGet("/bitacora/verificar", (ServicioAuditoria s, CancellationToken ct) => s.VerificarAsync(ct)).Requiere(Permiso.VerBitacora);
    }

    private static void MapearAjustes(RouteGroupBuilder g)
    {
        g.MapGet("", (ServicioAjustes s, CancellationToken ct) => s.ListarAsync(ct)).Requiere(Permiso.ConfigurarSistema);
        g.MapPut("/{clave}", (string clave, JsonElement valores, ServicioAjustes s, HttpContext ctx, CancellationToken ct) =>
            s.GuardarAsync(clave, valores, ctx.Contexto(), ct));
        g.MapGet("/publicos", (AlmacenAjustes a) => Results.Ok(new
        {
            negocio = a.Negocio.NombreComercial, tema = a.Apariencia.Tema, letra = a.Apariencia.TamanoLetra,
        }));
    }

    private static void MapearSistema(RouteGroupBuilder g)
    {
        g.MapGet("/diagnostico", DiagnosticoAsync).Requiere(Permiso.GestionarRespaldos);
        g.MapGet("/respaldos", (IServicioRespaldos r) => Results.Ok(new { carpeta = r.Carpeta, soportaRestaurar = r.SoportaRestaurar, lista = r.Listar() }))
            .Requiere(Permiso.GestionarRespaldos);
        g.MapPost("/respaldos", async (IServicioRespaldos r, ServicioAuditoria a, HttpContext ctx, CancellationToken ct) =>
        {
            var info = await r.CrearAsync("manual", ct);
            await a.RegistrarAsync(ctx.Contexto(), "Sistema", "Crear respaldo", $"Respaldo {info.Archivo}", info.Sha256, NivelAuditoria.Info, ct);
            return Results.Ok(info);
        }).Requiere(Permiso.GestionarRespaldos);
        g.MapPost("/respaldos/verificar", async (RespaldoCmd cmd, IServicioRespaldos r, CancellationToken ct) =>
            Results.Ok(new { valido = await r.VerificarAsync(cmd.Archivo, ct) })).Requiere(Permiso.GestionarRespaldos);
        g.MapPost("/respaldos/restaurar", RestaurarAsync).Requiere(Permiso.RestaurarRespaldos);
    }

    private static async Task<IResult> RestaurarAsync(RespaldoCmd cmd, IServicioRespaldos r, ServicioAuditoria a, HttpContext ctx, CancellationToken ct)
    {
        if (cmd.Confirmacion != "RESTAURAR") throw new ErrorDeNegocio("Escribí RESTAURAR para confirmar.");
        await a.RegistrarAsync(ctx.Contexto(), "Sistema", "Restaurar respaldo", $"Restauró {cmd.Archivo}", null, NivelAuditoria.Critico, ct);
        await r.RestaurarAsync(cmd.Archivo, ct);
        return Results.Ok(new { ok = true });
    }

    private static async Task<IResult> DiagnosticoAsync(IDiagnosticoSistema d, IServicioRespaldos r, ServicioAuditoria a, EventosEnVivo e,
        CancellationToken ct)
    {
        var ultimo = r.Listar().FirstOrDefault();
        var cadena = await a.VerificarAsync(ct);
        return Results.Ok(new
        {
            version = typeof(EndpointsAdministracion).Assembly.GetName().Version?.ToString() ?? "1.0",
            baseDatos = d.TipoBaseDatos, baseDisponible = await d.BaseDisponibleAsync(ct), bytesBase = d.BytesBase(),
            bytesLibres = d.BytesLibresDisco(), ultimoRespaldo = ultimo, pantallasConectadas = e.Conectados,
            bitacora = cadena, errores = d.ErroresRecientes(), inicio = Program.Inicio, servidor = Environment.MachineName,
            sistemaOperativo = System.Runtime.InteropServices.RuntimeInformation.OSDescription,
        });
    }
}
