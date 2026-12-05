#nullable enable
using System.Collections.Concurrent;
using System.Text.Json;
using System.Threading.Channels;
using Cantones.Application.Interfaces;

namespace Cantones.Api.Seguridad;

/// <summary>Reparte avisos a todas las pantallas abiertas por eventos del servidor (SSE). Pasa por el túnel sin problemas.</summary>
public sealed class EventosEnVivo : IEventos
{
    private readonly ConcurrentDictionary<Guid, Channel<string>> _oyentes = new();
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public void Publicar(string tema, object? datos = null)
    {
        var texto = $"event: {tema}\ndata: {JsonSerializer.Serialize(datos ?? new { }, Json)}\n\n";
        foreach (var c in _oyentes.Values) c.Writer.TryWrite(texto);
    }

    public int Conectados => _oyentes.Count;

    public async Task EscucharAsync(HttpContext ctx, CancellationToken ct)
    {
        var id = Guid.NewGuid();
        var canal = Channel.CreateBounded<string>(new BoundedChannelOptions(100) { FullMode = BoundedChannelFullMode.DropOldest });
        _oyentes[id] = canal;
        ctx.Response.Headers.ContentType = "text/event-stream";
        ctx.Response.Headers.CacheControl = "no-store";
        ctx.Response.Headers["X-Accel-Buffering"] = "no";
        try
        {
            await ctx.Response.WriteAsync("event: hola\ndata: {}\n\n", ct);
            await ctx.Response.Body.FlushAsync(ct);
            await Enviar(ctx, canal, ct);
        }
        catch (OperationCanceledException) { }
        finally
        {
            _oyentes.TryRemove(id, out _);
        }
    }

    private static async Task Enviar(HttpContext ctx, Channel<string> canal, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            using var espera = CancellationTokenSource.CreateLinkedTokenSource(ct);
            espera.CancelAfter(TimeSpan.FromSeconds(25));
            string mensaje;
            try { mensaje = await canal.Reader.ReadAsync(espera.Token); }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested) { mensaje = ": latido\n\n"; }
            await ctx.Response.WriteAsync(mensaje, ct);
            await ctx.Response.Body.FlushAsync(ct);
        }
    }
}
