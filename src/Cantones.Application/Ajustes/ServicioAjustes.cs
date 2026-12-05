#nullable enable
using System.Collections.Concurrent;
using System.Text.Json;
using Cantones.Application.Interfaces;
using Cantones.Application.Seguridad;
using Cantones.Domain;
using Cantones.Domain.Entidades;

namespace Cantones.Application.Ajustes;

/// <summary>Copia en memoria de los ajustes (se lee en cada cobro sin ir a la base). Se actualiza al guardar.</summary>
public sealed class AlmacenAjustes
{
    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly ConcurrentDictionary<string, ISeccionAjustes> _secciones = new();
    private readonly DatosNegocio _inicial;

    public AlmacenAjustes(DatosNegocio inicial) => _inicial = inicial;

    public T Obtener<T>(string clave) where T : class, ISeccionAjustes, new() =>
        (T)_secciones.GetOrAdd(clave, _ => Predeterminado(clave));

    public AjustesNegocio Negocio => Obtener<AjustesNegocio>("negocio");
    public AjustesFactura Factura => Obtener<AjustesFactura>("factura");
    public AjustesMoneda Moneda => Obtener<AjustesMoneda>("moneda");
    public AjustesVentas Ventas => Obtener<AjustesVentas>("ventas");
    public AjustesDelivery Delivery => Obtener<AjustesDelivery>("delivery");
    public AjustesCaja Caja => Obtener<AjustesCaja>("caja");
    public AjustesApariencia Apariencia => Obtener<AjustesApariencia>("apariencia");
    public AjustesSeguridad Seguridad => Obtener<AjustesSeguridad>("seguridad");
    public AjustesRespaldos Respaldos => Obtener<AjustesRespaldos>("respaldos");

    internal void Poner(string clave, ISeccionAjustes valor) => _secciones[clave] = valor;

    internal ISeccionAjustes Predeterminado(string clave)
    {
        var tipo = CatalogoAjustes.Secciones[clave].Tipo;
        var s = (ISeccionAjustes)Activator.CreateInstance(tipo)!;
        if (s is AjustesNegocio n) CopiarInicial(n);
        if (s is AjustesFactura f) CopiarImpresoras(f);
        if (s is AjustesRespaldos r && _inicial.CarpetaNube.Length > 0) r.CarpetaExterna = _inicial.CarpetaNube;
        if (s is AjustesMoneda mo)
        {
            mo.TipoCambioDolar = _inicial.TipoCambioDolar;
            if (_inicial.Bancos.Count > 0) mo.Bancos = _inicial.Bancos.ToList();
        }
        return s;
    }

    private void CopiarInicial(AjustesNegocio n)
    {
        n.NombreComercial = _inicial.Nombre;
        n.DireccionLinea1 = _inicial.DireccionLinea1;
        n.DireccionLinea2 = _inicial.DireccionLinea2;
        n.Ruc = _inicial.Ruc;
        n.Telefono = _inicial.Telefono;
    }

    /// <summary>Las impresoras que ya estaban configuradas en el sistema anterior se respetan.</summary>
    private void CopiarImpresoras(AjustesFactura f)
    {
        f.ImpresoraCaja = _inicial.ImpresoraCaja;
        f.ImpresoraCocina = _inicial.ImpresoraCocina;
        f.ImpresoraGaveta = _inicial.ImpresoraGaveta;
        f.ImprimirAlCobrar = _inicial.ImprimirAlCobrar;
        f.ImprimirComandaAlEnviar = _inicial.ImprimirComanda;
    }

    /// <summary>Arma los datos de la factura con los ajustes actuales.</summary>
    public DatosNegocio DatosFactura()
    {
        var n = Negocio;
        var f = Factura;
        return new DatosNegocio
        {
            Nombre = n.NombreComercial, DireccionLinea1 = n.DireccionLinea1, DireccionLinea2 = n.DireccionLinea2,
            Ruc = n.Ruc, Telefono = n.Telefono, TipoCambioDolar = Moneda.TipoCambioDolar, Bancos = Moneda.Bancos.ToList(),
            MensajeFinal1 = n.MensajeFinal1, MensajeFinal2 = n.MensajeFinal2, MostrarRuc = f.MostrarRuc,
            MostrarCajero = f.MostrarCajero, MostrarLogo = f.MostrarLogo, ImpresoraCaja = f.ImpresoraCaja,
            ImpresoraCocina = f.ImpresoraCocina, ImpresoraGaveta = f.ImpresoraGaveta,
        };
    }

    /// <summary>Al arrancar: si en la base anterior había impresoras configuradas, se usan como valor inicial.</summary>
    public void UsarConfiguracionAnterior(DatosNegocio anterior)
    {
        if (!string.IsNullOrWhiteSpace(anterior.ImpresoraCaja)) _inicial.ImpresoraCaja = anterior.ImpresoraCaja;
        if (!string.IsNullOrWhiteSpace(anterior.ImpresoraCocina)) _inicial.ImpresoraCocina = anterior.ImpresoraCocina;
        if (!string.IsNullOrWhiteSpace(anterior.ImpresoraGaveta)) _inicial.ImpresoraGaveta = anterior.ImpresoraGaveta;
        if (!string.IsNullOrWhiteSpace(anterior.Ruc) && string.IsNullOrWhiteSpace(_inicial.Ruc)) _inicial.Ruc = anterior.Ruc;
        if (!string.IsNullOrWhiteSpace(anterior.CarpetaNube)) _inicial.CarpetaNube = anterior.CarpetaNube;
        _inicial.ImprimirAlCobrar = anterior.ImprimirAlCobrar;
        _inicial.ImprimirComanda = anterior.ImprimirComanda;
    }
}

public sealed record SeccionAjustesDto(string Clave, string Titulo, string Descripcion, JsonElement Valores,
    DateTime? ActualizadoEn, string? ActualizadoPor);

/// <summary>Centro de Ajustes: leer y guardar cada sección con validación y bitácora.</summary>
public sealed class ServicioAjustes
{
    private readonly IDatos _datos;
    private readonly IUnidadDeTrabajo _uow;
    private readonly AlmacenAjustes _almacen;
    private readonly ServicioAuditoria _auditoria;
    private readonly IReloj _reloj;

    public ServicioAjustes(IDatos datos, IUnidadDeTrabajo uow, AlmacenAjustes almacen, ServicioAuditoria auditoria, IReloj reloj)
    {
        _datos = datos;
        _uow = uow;
        _almacen = almacen;
        _auditoria = auditoria;
        _reloj = reloj;
    }

    /// <summary>Carga todas las secciones guardadas al arrancar.</summary>
    public async Task CargarAsync(CancellationToken ct)
    {
        var guardadas = await _datos.ListaAsync(_datos.Consulta<SeccionAjustes>(), ct);
        foreach (var g in guardadas.Where(g => CatalogoAjustes.Secciones.ContainsKey(g.Clave)))
            _almacen.Poner(g.Clave, Leer(g.Clave, g.Json));
    }

    public async Task<IReadOnlyList<SeccionAjustesDto>> ListarAsync(CancellationToken ct)
    {
        var guardadas = (await _datos.ListaAsync(_datos.Consulta<SeccionAjustes>(), ct)).ToDictionary(g => g.Clave);
        return CatalogoAjustes.Secciones.Select(kv =>
        {
            guardadas.TryGetValue(kv.Key, out var g);
            return new SeccionAjustesDto(kv.Key, kv.Value.Titulo, kv.Value.Descripcion, ParaNavegador(kv.Key),
                g?.ActualizadoEn, g?.ActualizadoPor);
        }).ToList();
    }

    public async Task<SeccionAjustesDto> GuardarAsync(string clave, JsonElement valores, ContextoUsuario quien, CancellationToken ct)
    {
        quien.Exigir(Permiso.ConfigurarSistema);
        if (!CatalogoAjustes.Secciones.TryGetValue(clave, out var info)) throw new ErrorDeNegocio("Esa sección no existe.");
        var nueva = Leer(clave, valores.GetRawText());
        nueva.Validar();
        var antes = JsonSerializer.Serialize(ObtenerPorClave(clave), info.Tipo, AlmacenAjustes.Json);
        var json = JsonSerializer.Serialize(nueva, info.Tipo, AlmacenAjustes.Json);
        await Persistir(clave, json, quien, ct);
        _almacen.Poner(clave, nueva);
        await _auditoria.RegistrarAsync(quien, "Ajustes", "Cambiar ajustes", $"Cambió la sección «{info.Titulo}»",
            Diferencias(antes, json), NivelAuditoria.Advertencia, ct);
        return new SeccionAjustesDto(clave, info.Titulo, info.Descripcion, ParaNavegador(clave), _reloj.Ahora, quien.NombreUsuario);
    }

    private ISeccionAjustes ObtenerPorClave(string clave)
    {
        var metodo = typeof(AlmacenAjustes).GetMethod(nameof(AlmacenAjustes.Obtener))!.MakeGenericMethod(CatalogoAjustes.Secciones[clave].Tipo);
        return (ISeccionAjustes)metodo.Invoke(_almacen, new object[] { clave })!;
    }

    private async Task Persistir(string clave, string json, ContextoUsuario quien, CancellationToken ct)
    {
        var existente = await _datos.PrimeroAsync(_datos.Consulta<SeccionAjustes>().Where(s => s.Clave == clave), ct);
        if (existente is null) _datos.Agregar(new SeccionAjustes(clave, json, _reloj.Ahora, quien.NombreUsuario));
        else existente.Actualizar(json, _reloj.Ahora, quien.NombreUsuario);
        await _uow.GuardarCambiosAsync(ct);
    }

    private JsonElement ParaNavegador(string clave)
    {
        var actual = ObtenerPorClave(clave);
        return JsonSerializer.SerializeToElement(actual, actual.GetType(), AlmacenAjustes.Json);
    }

    private static ISeccionAjustes Leer(string clave, string json)
    {
        try
        {
            return (ISeccionAjustes)(JsonSerializer.Deserialize(json, CatalogoAjustes.Secciones[clave].Tipo, AlmacenAjustes.Json)
                ?? throw new ErrorDeNegocio("Ajustes vacíos."));
        }
        catch (JsonException)
        {
            throw new ErrorDeNegocio("Hay un valor con formato incorrecto en los ajustes.");
        }
    }

    private static string Diferencias(string antes, string despues)
    {
        var a = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(antes, AlmacenAjustes.Json) ?? new();
        var d = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(despues, AlmacenAjustes.Json) ?? new();
        var cambios = d.Where(kv => !a.TryGetValue(kv.Key, out var v) || v.GetRawText() != kv.Value.GetRawText())
            .Select(kv => $"{kv.Key}: {(a.TryGetValue(kv.Key, out var v) ? v.GetRawText() : "∅")} → {kv.Value.GetRawText()}");
        return string.Join("; ", cambios);
    }
}
