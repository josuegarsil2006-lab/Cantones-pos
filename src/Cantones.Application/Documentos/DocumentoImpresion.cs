#nullable enable
namespace Cantones.Application.Documentos;

/// <summary>
/// Una línea del papel de 80 mm. Puntos = tamaño de letra exacto del sistema anterior (7.2, 8.5, 9.5…).
/// Si tiene texto a la derecha, se imprime como fila de dos columnas.
/// </summary>
public sealed record LineaDocumento(string Texto, string? Derecha, decimal Puntos, bool Centrado, bool EsSeparador, bool Negrita = true)
{
    public static LineaDocumento Separador() => new(string.Empty, null, 8m, false, true);
    public static LineaDocumento Centro(string texto, decimal puntos, bool negrita = true) => new(texto, null, puntos, true, false, negrita);
    public static LineaDocumento Izquierda(string texto, decimal puntos, bool negrita = true) => new(texto, null, puntos, false, false, negrita);
    public static LineaDocumento Fila(string izquierda, string derecha, decimal puntos, bool negrita = true) => new(izquierda, derecha, puntos, false, false, negrita);
}

/// <summary>Tipo: "factura", "comanda" o "entrega" (hoja de entrega del delivery). Cada uno usa sus márgenes.</summary>
public sealed record DocumentoImpresion(string Tipo, string Titulo, IReadOnlyList<LineaDocumento> Lineas);
