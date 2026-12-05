#nullable enable
using Cantones.Application.Interfaces;
using Cantones.Application.Seguridad;
using Cantones.Domain;
using Cantones.Domain.Entidades;

namespace Cantones.Application.Administracion;

public sealed record ProductoAdminDto(int Id, string Nombre, decimal Precio, string Categoria, bool Disponible, string? FotoRuta,
    string Modificadores, string? NotaCocina, bool EsOferta, string? DescripcionOferta);

public sealed record CategoriaDto(int Id, string Nombre, int Orden, int Productos);

public sealed record CatalogoAdminDto(IReadOnlyList<CategoriaDto> Categorias, IReadOnlyList<ProductoAdminDto> Productos);

public sealed record ProductoCmd(string Nombre, decimal Precio, string Categoria, bool Disponible, string? Modificadores,
    string? NotaCocina, bool EsOferta, string? DescripcionOferta);

public sealed record CategoriaCmd(string Nombre);

/// <summary>Productos y categorías del menú (solo quien tenga el permiso "Productos y precios").</summary>
public sealed class ServicioProductos
{
    private readonly IDatos _datos;
    private readonly IUnidadDeTrabajo _uow;
    private readonly ServicioAuditoria _auditoria;
    private readonly IEventos _eventos;

    public ServicioProductos(IDatos datos, IUnidadDeTrabajo uow, ServicioAuditoria auditoria, IEventos eventos)
    {
        _datos = datos;
        _uow = uow;
        _auditoria = auditoria;
        _eventos = eventos;
    }

    public async Task<CatalogoAdminDto> CatalogoAsync(ContextoUsuario quien, CancellationToken ct)
    {
        quien.Exigir(Permiso.ModificarProductos);
        var productos = await _datos.ListaAsync(_datos.Consulta<Producto>(), ct);
        var categorias = await _datos.ListaAsync(_datos.Consulta<Categoria>(), ct);
        var conteo = productos.GroupBy(p => p.Categoria).ToDictionary(g => g.Key, g => g.Count());
        return new CatalogoAdminDto(
            categorias.OrderBy(c => c.Orden).ThenBy(c => c.Nombre).Select(c => new CategoriaDto(c.Id, c.Nombre, c.Orden, conteo.GetValueOrDefault(c.Nombre))).ToList(),
            productos.OrderBy(p => p.Categoria).ThenBy(p => p.Nombre).Select(ADto).ToList());
    }

    public async Task<ProductoAdminDto> GuardarAsync(int? id, ProductoCmd cmd, ContextoUsuario quien, CancellationToken ct)
    {
        quien.Exigir(Permiso.ModificarProductos);
        await ExigirCategoria(cmd.Categoria, ct);
        var p = id is null ? new Producto(cmd.Nombre, cmd.Precio, cmd.Categoria) : await Buscar(id.Value, ct);
        var antes = id is null ? null : $"{p.Nombre} C${p.Precio:0.00}";
        p.CambiarDatos(cmd.Nombre, cmd.Precio, cmd.Categoria);
        p.DefinirExtras((cmd.Modificadores ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries), cmd.NotaCocina, p.FotoRuta);
        p.CambiarDisponibilidad(cmd.Disponible);
        p.DefinirOferta(cmd.EsOferta, cmd.DescripcionOferta);
        if (id is null) _datos.Agregar(p);
        await _uow.GuardarCambiosAsync(ct);
        await _auditoria.RegistrarAsync(quien, "Productos", id is null ? "Crear producto" : "Editar producto",
            $"{p.Nombre} · C${p.Precio:0.00} · {p.Categoria}", antes is null ? null : $"Antes: {antes}", NivelAuditoria.Advertencia, ct);
        _eventos.Publicar("menu");
        return ADto(p);
    }

    public async Task<ProductoAdminDto> DisponibleAsync(int id, bool disponible, ContextoUsuario quien, CancellationToken ct)
    {
        quien.Exigir(Permiso.ModificarProductos);
        var p = await Buscar(id, ct);
        p.CambiarDisponibilidad(disponible);
        await _uow.GuardarCambiosAsync(ct);
        await _auditoria.RegistrarAsync(quien, "Productos", disponible ? "Activar producto" : "Agotar producto", p.Nombre, null, NivelAuditoria.Info, ct);
        _eventos.Publicar("menu");
        return ADto(p);
    }

    /// <summary>Guarda la ruta de la foto ya copiada a la carpeta de fotos (la API valida el archivo).</summary>
    public async Task<ProductoAdminDto> FotoAsync(int id, string? ruta, ContextoUsuario quien, CancellationToken ct)
    {
        quien.Exigir(Permiso.ModificarProductos);
        var p = await Buscar(id, ct);
        p.CambiarFoto(ruta);
        await _uow.GuardarCambiosAsync(ct);
        await _auditoria.RegistrarAsync(quien, "Productos", ruta is null ? "Quitar foto" : "Cambiar foto", p.Nombre, null, NivelAuditoria.Info, ct);
        _eventos.Publicar("menu");
        return ADto(p);
    }

    public async Task EliminarAsync(int id, ContextoUsuario quien, CancellationToken ct)
    {
        quien.Exigir(Permiso.ModificarProductos);
        var p = await Buscar(id, ct);
        _datos.Quitar(p);
        await _uow.GuardarCambiosAsync(ct);
        await _auditoria.RegistrarAsync(quien, "Productos", "Eliminar producto", $"{p.Nombre} · C${p.Precio:0.00}",
            "Las facturas viejas conservan el nombre y el precio.", NivelAuditoria.Advertencia, ct);
        _eventos.Publicar("menu");
    }

    public async Task<CategoriaDto> CrearCategoriaAsync(CategoriaCmd cmd, ContextoUsuario quien, CancellationToken ct)
    {
        quien.Exigir(Permiso.ModificarProductos);
        var nombre = (cmd.Nombre ?? "").Trim();
        if (await _datos.PrimeroAsync(_datos.Consulta<Categoria>().Where(c => c.Nombre == nombre), ct) is not null)
            throw new ErrorDeNegocio("Ya existe una categoría con ese nombre.");
        var orden = await _datos.ContarAsync(_datos.Consulta<Categoria>(), ct) + 1;
        var c = new Categoria(nombre, orden);
        _datos.Agregar(c);
        await _uow.GuardarCambiosAsync(ct);
        await _auditoria.RegistrarAsync(quien, "Productos", "Crear categoría", c.Nombre, null, NivelAuditoria.Info, ct);
        return new CategoriaDto(c.Id, c.Nombre, c.Orden, 0);
    }

    /// <summary>Renombrar también cambia la categoría de sus productos.</summary>
    public async Task RenombrarCategoriaAsync(int id, CategoriaCmd cmd, ContextoUsuario quien, CancellationToken ct)
    {
        quien.Exigir(Permiso.ModificarProductos);
        var c = await _datos.PrimeroAsync(_datos.Consulta<Categoria>().Where(x => x.Id == id), ct) ?? throw new ErrorDeNegocio("Esa categoría no existe.");
        var antes = c.Nombre;
        c.Renombrar(cmd.Nombre);
        foreach (var p in await _datos.ListaAsync(_datos.Consulta<Producto>().Where(p => p.Categoria == antes), ct))
            p.CambiarDatos(p.Nombre, p.Precio, c.Nombre);
        await _uow.GuardarCambiosAsync(ct);
        await _auditoria.RegistrarAsync(quien, "Productos", "Renombrar categoría", $"{antes} → {c.Nombre}", null, NivelAuditoria.Info, ct);
        _eventos.Publicar("menu");
    }

    /// <summary>Recibe los Id en el orden en que deben salir en Ventas.</summary>
    public async Task OrdenarCategoriasAsync(IReadOnlyList<int> ids, ContextoUsuario quien, CancellationToken ct)
    {
        quien.Exigir(Permiso.ModificarProductos);
        var categorias = await _datos.ListaAsync(_datos.Consulta<Categoria>(), ct);
        foreach (var c in categorias)
        {
            var i = ids.ToList().IndexOf(c.Id);
            c.CambiarOrden(i < 0 ? 999 : i + 1);
        }
        await _uow.GuardarCambiosAsync(ct);
        _eventos.Publicar("menu");
    }

    public async Task EliminarCategoriaAsync(int id, ContextoUsuario quien, CancellationToken ct)
    {
        quien.Exigir(Permiso.ModificarProductos);
        var c = await _datos.PrimeroAsync(_datos.Consulta<Categoria>().Where(x => x.Id == id), ct) ?? throw new ErrorDeNegocio("Esa categoría no existe.");
        if (await _datos.ContarAsync(_datos.Consulta<Producto>().Where(p => p.Categoria == c.Nombre), ct) > 0)
            throw new ErrorDeNegocio("Esa categoría todavía tiene productos. Movelos o eliminalos primero.");
        _datos.Quitar(c);
        await _uow.GuardarCambiosAsync(ct);
        await _auditoria.RegistrarAsync(quien, "Productos", "Eliminar categoría", c.Nombre, null, NivelAuditoria.Info, ct);
    }

    private async Task ExigirCategoria(string nombre, CancellationToken ct)
    {
        var n = (nombre ?? "").Trim();
        if (n.Length == 0) throw new ErrorDeNegocio("Elegí la categoría.");
        if (await _datos.PrimeroAsync(_datos.Consulta<Categoria>().Where(c => c.Nombre == n), ct) is null)
            throw new ErrorDeNegocio("Esa categoría no existe. Creala primero.");
    }

    private async Task<Producto> Buscar(int id, CancellationToken ct) =>
        await _datos.PrimeroAsync(_datos.Consulta<Producto>().Where(p => p.Id == id), ct) ?? throw new ErrorDeNegocio("Ese producto no existe.");

    private static ProductoAdminDto ADto(Producto p) => new(p.Id, p.Nombre, p.Precio, p.Categoria, p.Disponible, p.FotoRuta,
        p.Modificadores, p.NotaCocina, p.EsOferta, p.DescripcionOferta);
}
