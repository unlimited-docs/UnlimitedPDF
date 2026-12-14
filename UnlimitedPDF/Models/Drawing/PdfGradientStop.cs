namespace UnlimitedPDF;

/// <summary>
/// One colour stop of a gradient: where it sits from 0 (start) to 1 (end), its colour, and its opacity.
/// </summary>
public sealed class PdfGradientStop
{
    #region Constructors and Finalizers

    /// <summary>
    /// Creates a stop.
    /// </summary>
    /// <param name="offset">Where the stop sits, from 0 (the gradient's start) to 1 (its end).</param>
    /// <param name="color">The colour, each channel from 0 to 1.</param>
    /// <param name="opacity">The opacity from 0 (invisible) to 1 (opaque).</param>
    /// <exception cref="ArgumentNullException"><paramref name="color"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The offset, a colour channel, or the opacity is outside 0 to
    /// 1.</exception>
    [AddedVersion("1.3.0")]
    [Description("Creates a gradient stop at an offset from 0 to 1, with a colour and an opacity.")]
    public PdfGradientStop(double offset, PdfColor color, double opacity = 1)
    {
        if (double.IsNaN(offset) || offset < 0 || offset > 1)
            throw new ArgumentOutOfRangeException(nameof(offset), offset, "The offset must be a number from 0 to 1.");
        PdfPageDrawing.EnsureColor(color, nameof(color));
        PdfPageDrawing.EnsureOpacity(opacity, nameof(opacity));

        Offset = offset;
        Color = color;
        Opacity = opacity;
    }

    #endregion

    #region Properties, Indexers

    /// <summary>
    /// Gets the stop's colour.
    /// </summary>
    [AddedVersion("1.3.0")]
    [Description("Gets the stop's colour.")]
    public PdfColor Color { get; }

    /// <summary>
    /// Gets where the stop sits, from 0 (start) to 1 (end).
    /// </summary>
    [AddedVersion("1.3.0")]
    [Description("Gets where the stop sits, from 0 to 1.")]
    public double Offset { get; }

    /// <summary>
    /// Gets the stop's opacity, from 0 to 1.
    /// </summary>
    [AddedVersion("1.3.0")]
    [Description("Gets the stop's opacity, from 0 to 1.")]
    public double Opacity { get; }

    #endregion
}
