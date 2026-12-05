#nullable enable
using System.Globalization;
using Cantones.Application.Interfaces;
using Cantones.Domain;
using Cantones.Domain.Entidades;

namespace Cantones.Application.Documentos;

/// <summary>
/// Patrón Factory: arma la factura, la hoja de entrega y la comanda con los MISMOS textos, orden y
/// tamaños de letra que tickets.py del sistema anterior (Helvetica Bold, papel de 80 mm).
/// </summary>
public sealed class FabricaDocumentos : IFabricaDocumentos
{
    private static readonly CultureInfo Cultura = CultureInfo.InvariantCulture;

    public DocumentoImpresion CrearFactura(Factura factura, DatosNegocio negocio)
    {
        var l = new List<LineaDocumento>();
        Encabezado(l, factura, negocio);
        Items(l, factura);
        Totales(l, factura);
        if (!factura.EsPendiente) Pago(l, factura);
        if (negocio.MensajeFinal1.Length > 0) l.Add(LineaDocumento.Centro(negocio.MensajeFinal1, 9m));
        if (negocio.MensajeFinal2.Length > 0) l.Add(LineaDocumento.Centro(negocio.MensajeFinal2, 10.5m));
        return new DocumentoImpresion("factura", $"Factura {factura.Id:00000}", l);
    }

    /// <summary>Cuenta para mostrarle al cliente antes de pagar. No es factura: no lleva número ni forma de pago.</summary>
    public DocumentoImpresion CrearPrefactura(Pedido p, DatosNegocio n, DateTime ahora)
    {
        var l = new List<LineaDocumento> { LineaDocumento.Centro(n.Nombre, 9.5m), LineaDocumento.Centro("PREFACTURA", 11m),
            LineaDocumento.Centro("Cuenta para revisar. No es una factura.", 7.5m, false), LineaDocumento.Separador(),
            LineaDocumento.Fila(p.Titulo, ahora.ToString("dd/MM/yyyy HH:mm", Cultura), 7.5m) };
        if (p.NombreCliente is not null) l.Add(LineaDocumento.Centro(p.NombreCliente, 11m));
        if (n.MostrarCajero && p.NombreEmpleado.Length > 0) l.Add(LineaDocumento.Centro($"Le atendió: {p.NombreEmpleado}", 8.5m));
        l.Add(LineaDocumento.Separador());
        l.Add(LineaDocumento.Fila("CANT  DESCRIPCIÓN", "IMPORTE", 8.5m));
        foreach (var i in p.Items)
        {
            l.Add(LineaDocumento.Fila($"{i.Cantidad}  {i.Nombre}", Monto(i.Subtotal), 8.5m));
            if (i.Cantidad > 1) l.Add(LineaDocumento.Izquierda($"   {i.Cantidad} x {Monto(i.PrecioUnitario)}", 7.2m));
        }
        l.Add(LineaDocumento.Separador());
        if (p.MontoDescuento > 0)
        {
            l.Add(LineaDocumento.Fila("Subtotal", Monto(p.Subtotal), 8m));
            l.Add(LineaDocumento.Fila("Descuento", "-" + Monto(p.MontoDescuento), 8m));
        }
        if (p.CostoEnvio > 0) l.Add(LineaDocumento.Fila("Envío", Monto(p.CostoEnvio), 8m));
        l.Add(LineaDocumento.Fila("TOTAL A PAGAR", Monto(p.Total), 10m));
        l.Add(LineaDocumento.Separador());
        if (n.MensajeFinal2.Length > 0) l.Add(LineaDocumento.Centro(n.MensajeFinal2, 10.5m));
        return new DocumentoImpresion("factura", $"Prefactura {p.Titulo}", l);
    }

    /// <summary>Papelito para el repartidor: a quién entregar, dónde y cuánto cobrar (como generar_guia_delivery_pdf).</summary>
    public DocumentoImpresion CrearHojaEntrega(Factura f, DatosNegocio negocio)
    {
        if (f.Tipo != TipoOrden.Delivery) throw new ErrorDeNegocio("Esa factura no es de delivery.");
        var e = f.Entrega;
        var l = new List<LineaDocumento>
        {
            LineaDocumento.Centro("HOJA DE ENTREGA", 10m), LineaDocumento.Centro(negocio.Nombre, 8m, false), LineaDocumento.Separador(),
            LineaDocumento.Fila("Pedido:", $"{f.Id:00000}", 9m), LineaDocumento.Fila("Hora:", f.Fecha.ToString("dd/MM/yyyy HH:mm", Cultura), 8m, false),
            LineaDocumento.Separador(),
        };
        Dato(l, "ENTREGAR A:", f.NombreCliente, 16m, true);
        Dato(l, "TELÉFONO:", e?.Telefono, 12m, true);
        Dato(l, "DIRECCIÓN:", e?.Direccion, 9.5m, false);
        if (!string.IsNullOrWhiteSpace(e?.Referencia)) Dato(l, "REFERENCIA:", e.Referencia, 9m, false);
        l.Add(LineaDocumento.Separador());
        l.Add(LineaDocumento.Izquierda("PEDIDO:", 8m));
        foreach (var i in f.Items)
        {
            l.Add(LineaDocumento.Izquierda($"{i.Cantidad}  {i.Nombre}", 11m));
            if (i.Modificadores.Length > 0) l.Add(LineaDocumento.Izquierda($"   * {i.Modificadores}", 8m, false));
            if (i.Nota is not null) l.Add(LineaDocumento.Izquierda($"   nota: {i.Nota}", 8m, false));
        }
        CobroEntrega(l, f);
        l.Add(LineaDocumento.Centro($"Cualquier duda: {negocio.Telefono}", 7.5m, false));
        return new DocumentoImpresion("entrega", $"Hoja de entrega {f.Id:00000}", l);
    }

    public DocumentoImpresion CrearComanda(Pedido pedido,
        IReadOnlyList<(string Nombre, int Cantidad, string Modificadores, string? Nota)> lineas, DateTime ahora)
    {
        var l = new List<LineaDocumento>
        {
            LineaDocumento.Centro("COMANDA DE COCINA", 9m),
            LineaDocumento.Centro(pedido.Titulo, 13m),
            LineaDocumento.Fila(pedido.NombreEmpleado, ahora.ToString("dd/MM/yyyy HH:mm", Cultura), 8m),
        };
        if (pedido.NombreCliente is not null) l.Add(LineaDocumento.Centro(pedido.NombreCliente, 11m));
        l.Add(LineaDocumento.Separador());
        foreach (var x in lineas)
        {
            l.Add(LineaDocumento.Izquierda($"{x.Cantidad}  {x.Nombre}", 11m));
            if (x.Modificadores.Length > 0) l.Add(LineaDocumento.Izquierda($"   * {x.Modificadores}", 9m));
            if (x.Nota is not null) l.Add(LineaDocumento.Izquierda($"   {x.Nota}", 9m));
        }
        return new DocumentoImpresion("comanda", $"Comanda {pedido.Titulo}", l);
    }

    private static void Encabezado(List<LineaDocumento> l, Factura f, DatosNegocio n)
    {
        l.Add(LineaDocumento.Centro(n.Nombre, 9.5m));
        var datos = new[] { n.DireccionLinea1, n.DireccionLinea2, n.MostrarRuc && n.Ruc.Length > 0 ? $"RUC {n.Ruc}" : "", n.Telefono };
        foreach (var dato in datos.Where(d => d.Length > 0)) l.Add(LineaDocumento.Centro(dato, 8.5m));
        l.Add(LineaDocumento.Separador());
        l.Add(LineaDocumento.Fila($"Factura {f.Id:00000}", f.Fecha.ToString("dd/MM/yyyy HH:mm", Cultura), 7.5m));
        if (f.NombreCliente is not null)
        {
            var general = f.NombreCliente.Trim().Equals("cliente general", StringComparison.OrdinalIgnoreCase);
            l.Add(LineaDocumento.Centro(f.NombreCliente, general ? 8m : 12m));
        }
        l.Add(LineaDocumento.Centro(f.EtiquetaTipo, 10m));
        if (n.MostrarCajero && f.NombreEmpleado.Length > 0) l.Add(LineaDocumento.Centro($"Le atendió: {f.NombreEmpleado}", 8.5m));
        if (f.EsPendiente) l.Add(LineaDocumento.Centro("PENDIENTE DE PAGO", 7.5m));
        l.Add(LineaDocumento.Separador());
    }

    private static void Items(List<LineaDocumento> l, Factura f)
    {
        l.Add(LineaDocumento.Fila("CANT  DESCRIPCIÓN", "IMPORTE", 8.5m));
        foreach (var i in f.Items)
        {
            l.Add(LineaDocumento.Fila($"{i.Cantidad}  {i.Nombre}", Monto(i.Subtotal), 8.5m));
            if (i.Cantidad > 1) l.Add(LineaDocumento.Izquierda($"   {i.Cantidad} x {Monto(i.PrecioUnitario)}", 7.2m));
            if (i.Modificadores.Length > 0) l.Add(LineaDocumento.Izquierda($"   * {i.Modificadores}", 7.2m));
            if (i.Nota is not null) l.Add(LineaDocumento.Izquierda($"   {i.Nota}", 7.2m));
        }
        l.Add(LineaDocumento.Separador());
    }

    private static void Totales(List<LineaDocumento> l, Factura f)
    {
        var comida = Math.Max(0, f.Subtotal - f.Descuento);
        if (f.Descuento > 0)
        {
            l.Add(LineaDocumento.Fila("Subtotal", Monto(f.Subtotal), 8m));
            l.Add(LineaDocumento.Fila("Descuento", "-" + Monto(f.Descuento), 8m));
        }
        if (f.Tipo == TipoOrden.Delivery && f.Descuento <= 0) l.Add(LineaDocumento.Fila("Subtotal", Monto(comida), 8m));
        if (f.Tipo == TipoOrden.Delivery && f.CostoEnvio > 0)
        {
            l.Add(LineaDocumento.Fila("Envío", Monto(f.CostoEnvio), 8m));
            l.Add(LineaDocumento.Fila("TOTAL CON ENVÍO", Monto(comida + f.CostoEnvio), 9.5m));
        }
        else l.Add(LineaDocumento.Fila("TOTAL", Monto(comida), 9.5m));
        l.Add(LineaDocumento.Separador());
    }

    private static void Pago(List<LineaDocumento> l, Factura f)
    {
        l.Add(LineaDocumento.Izquierda($"Pago: {f.NombreMetodo}", 8.2m));
        foreach (var p in f.Pagos) LineaPago(l, p, f.EsMixta);
        if (f.Pagos.Any(p => p.Metodo == MetodoPago.EfectivoCordobas) && !f.Pagos.Any(p => p.Metodo == MetodoPago.EfectivoDolares))
            l.Add(LineaDocumento.Fila("Cambio", Monto(f.Cambio), 8.5m));
        if (f.Pagos.FirstOrDefault(p => p.Metodo == MetodoPago.EfectivoDolares) is { } d)
        {
            l.Add(LineaDocumento.Fila("Cambio C$", Monto(f.Cambio), 8.5m));
            var tasa = d.TipoCambio ?? 0;
            l.Add(LineaDocumento.Fila("Cambio US$", "$" + (tasa > 0 ? Dinero.Redondear(f.Cambio / tasa) : 0).ToString("0.00", Cultura), 8.5m));
        }
        if (f.Pagos.Any(p => p.Metodo == MetodoPago.Transferencia)) l.Add(LineaDocumento.Centro("CANCELADO", 9.5m));
        foreach (var p in f.Pagos.Where(p => p.Banco is not null)) l.Add(LineaDocumento.Izquierda($"Banco: {p.Banco}", 8m));
        foreach (var p in f.Pagos.Where(p => p.Referencia is not null)) l.Add(LineaDocumento.Izquierda($"Ref: {p.Referencia}", 8m));
        l.Add(LineaDocumento.Separador());
    }

    private static void LineaPago(List<LineaDocumento> l, FacturaPago p, bool mixta)
    {
        if (p.Metodo == MetodoPago.EfectivoDolares && p.MontoDolares is not null)
            l.Add(LineaDocumento.Fila("Recibido", $"${p.MontoDolares.Value.ToString("0.00", Cultura)} ({Monto(p.MontoRecibido)})", 8.2m));
        else if (p.Metodo == MetodoPago.EfectivoCordobas)
            l.Add(LineaDocumento.Fila(mixta ? "Efectivo recibido" : "Recibido", Monto(p.MontoRecibido), 8.2m));
        else if (mixta)
            l.Add(LineaDocumento.Fila(p.NombreMetodo, Monto(p.Aplicado), 8.2m));
    }

    private static void Dato(List<LineaDocumento> l, string titulo, string? valor, decimal puntos, bool negrita)
    {
        l.Add(LineaDocumento.Izquierda(titulo, 8m));
        l.Add(LineaDocumento.Izquierda(string.IsNullOrWhiteSpace(valor) ? "-" : valor, puntos, negrita));
    }

    private static void CobroEntrega(List<LineaDocumento> l, Factura f)
    {
        var comida = Math.Max(0, f.Subtotal - f.Descuento);
        var total = comida + f.CostoEnvio;
        l.Add(LineaDocumento.Separador());
        l.Add(LineaDocumento.Fila("Comida:", Monto(comida), 9m));
        if (f.CostoEnvio > 0) l.Add(LineaDocumento.Fila("Envío:", Monto(f.CostoEnvio), 9m));
        l.Add(LineaDocumento.Fila("TOTAL PEDIDO:", Monto(total), 10m));
        l.Add(LineaDocumento.Separador());
        if (f.EsPendiente)
        {
            l.Add(LineaDocumento.Izquierda("COBRAR AL ENTREGAR:", 9.5m));
            l.Add(LineaDocumento.Centro("C$ " + total.ToString("0.00", Cultura), 13m));
            if (f.CostoEnvio > 0) l.Add(LineaDocumento.Centro($"(comida {Monto(comida)} + envío {Monto(f.CostoEnvio)})", 7.5m, false));
        }
        else
        {
            l.Add(LineaDocumento.Centro("CANCELADO", 13m));
            l.Add(LineaDocumento.Centro("NO COBRAR", 10m));
        }
        l.Add(LineaDocumento.Separador());
    }

    private static string Monto(decimal valor) => "C$" + valor.ToString("0.00", Cultura);
}
