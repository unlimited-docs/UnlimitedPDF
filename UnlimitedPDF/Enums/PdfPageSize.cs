namespace UnlimitedPDF;

/// <summary>
/// Enum represents various standard PDF page sizes.
/// </summary>
public enum PdfPageSize
{
    // ISO A Series (portrait orientation)
    A0,
    A1,
    A2,
    A3,
    A4,
    A5,
    A6,

    // US Standard Sizes (portrait orientation, except Ledger, which is wide)
    Executive,
    Ledger,
    Legal,
    Letter,
    Tabloid,

    // Other Common Sizes
    B4,
    B5,
    Statement,
    HalfLetter
}
