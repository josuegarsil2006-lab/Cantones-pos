#nullable enable
using Cantones.Application.Interfaces;
using Cantones.Application.Seguridad;
using Cantones.Domain;
using Cantones.Domain.Entidades;

namespace Cantones.Application.Administracion;

public sealed record ClienteDto(int Id, string Nombre, string? Telefono, string? Direccion, string? Referencia, string? Notas,
    DateTime FechaCreacion, DateTime? FechaUltimoPedido, int TotalPedidos);

public sealed record ClienteGuardarCmd(string Nombre, string? Telefono, string? Direccion, string? Referencia, string? Notas);

/// <summary>Clientes de delivery: se buscan por nombre o teléfono al tomar el pedido.</summary>
public sealed class ServicioClientes
{
    private readonly IDatos _datos;
    private readonly IUnidadDeTrabajo _uow;
    private readonly IReloj _reloj;
    private readonly ServicioAuditoria _auditoria;

    public ServicioClientes(IDatos datos, IUnidadDeTrabajo uow, IReloj reloj, ServicioAuditoria auditoria)
    {
        _datos = datos;
        _uow = uow;
        _reloj = reloj;
        _auditoria = auditoria;
    }

    private static void ExigirClientes(ContextoUsuario quien)
    {
        if (!quien.Tiene(Permiso.CrearVentas) && !quien.Tiene(Permiso.GestionarClientes)) quien.Exigir(Permiso.GestionarClientes);
    }

    public async Task<IReadOnlyList<ClienteDto>> BuscarAsync(string? texto, ContextoUsuario quien, CancellationToken ct)
    {
        ExigirClientes(quien);
        var q = _datos.Consulta<Cliente>();
        if (!string.IsNullOrWhiteSpace(texto))
        {
            // Se filtra en memoria: sin importar mayúsculas ni tildes ("josue" encuentra "Josué"), y el teléfono sin guiones ni espacios.
            var todos = await _datos.ListaAsync(q.OrderBy(c => c.Nombre), ct);
            var t = Normalizar(texto);
            var digitos = new string(texto.Where(char.IsDigit).ToArray());
            var coinciden = todos.Where(c => Normalizar(c.Nombre).Contains(t) || Normalizar(c.Direccion).Contains(t) ||
                (digitos.Length >= 3 && new string((c.Telefono ?? "").Where(char.IsDigit).ToArray()).Contains(digitos))).ToList();
            return coinciden.OrderByDescending(c => c.FechaUltimoPedido).ThenBy(c => c.Nombre).Take(300).Select(ADto).ToList();
        }
        var lista = await _datos.ListaAsync(q.OrderBy(c => c.Nombre), ct);
        return lista.Select(ADto).ToList();
    }

    public async Task<ClienteDto> GuardarAsync(int? id, ClienteGuardarCmd cmd, ContextoUsuario quien, CancellationToken ct)
    {
        ExigirClientes(quien);
        var c = id is null ? null : await Buscar(id.Value, ct);
        if (c is null)
        {
            c = new Cliente(cmd.Nombre, cmd.Telefono, cmd.Direccion, cmd.Referencia, cmd.Notas, _reloj.Ahora);
            _datos.Agregar(c);
        }
        else c.Cambiar(cmd.Nombre, cmd.Telefono, cmd.Direccion, cmd.Referencia, cmd.Notas);
        await _uow.GuardarCambiosAsync(ct);
        await _auditoria.RegistrarAsync(quien, "Clientes", id is null ? "Crear cliente" : "Editar cliente", c.Nombre, c.Telefono,
            NivelAuditoria.Info, ct);
        return ADto(c);
    }

    public async Task EliminarAsync(int id, ContextoUsuario quien, CancellationToken ct)
    {
        quien.Exigir(Permiso.GestionarClientes);
        var c = await Buscar(id, ct);
        _datos.Quitar(c);
        await _uow.GuardarCambiosAsync(ct);
        await _auditoria.RegistrarAsync(quien, "Clientes", "Eliminar cliente", c.Nombre, c.Telefono, NivelAuditoria.Advertencia, ct);
    }

    private static string Normalizar(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return "";
        var d = s.Trim().ToLowerInvariant().Normalize(System.Text.NormalizationForm.FormD);
        return new string(d.Where(ch => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(ch) != System.Globalization.UnicodeCategory.NonSpacingMark).ToArray());
    }

    private async Task<Cliente> Buscar(int id, CancellationToken ct) =>
        await _datos.PrimeroAsync(_datos.Consulta<Cliente>().Where(c => c.Id == id), ct) ?? throw new ErrorDeNegocio("Ese cliente no existe.");

    private static ClienteDto ADto(Cliente c) => new(c.Id, c.Nombre, c.Telefono, c.Direccion, c.Referencia, c.Notas,
        c.FechaCreacion, c.FechaUltimoPedido, c.TotalPedidos);
}
