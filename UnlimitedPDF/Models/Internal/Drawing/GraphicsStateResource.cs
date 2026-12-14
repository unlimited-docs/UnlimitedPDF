namespace UnlimitedPDF.Models.Internal.Drawing;

/// <summary>
/// A graphics state for transparency (WR-043): fill opacity (<c>/ca</c>), stroke opacity (<c>/CA</c>), and an optional
/// luminosity soft mask. Opacities multiply with what is already on the page; opacity 1 writes no state.
/// </summary>
internal sealed class GraphicsStateResource : DrawingResource
{
    #region Constructors and Finalizers

    /// <summary>
    /// Creates a graphics state with the given opacities and optional soft mask.
    /// </summary>
    public GraphicsStateResource(double fillOpacity, double strokeOpacity, DrawingResource? softMask = null)
    {
        FillOpacity = fillOpacity;
        StrokeOpacity = strokeOpacity;
        SoftMask = softMask;
    }

    #endregion

    #region Methods

    #region Public Methods

    /// <summary>
    /// Appends the operator that sets <paramref name="state"/>, when there is one.
    /// </summary>
    public static void Append(StringBuilder sb, PageDrawSink sink, GraphicsStateResource? state)
    {
        if (state is null) return;
        sb.Append(sink.Drawing.Name(state)).Append(" gs\n"); // gs = set the graphics state
    }

    /// <summary>
    /// Returns the graphics state a call needs, or null when it is fully opaque and has no mask (AC-04).
    /// </summary>
    public static GraphicsStateResource? For(double fillOpacity, double strokeOpacity, DrawingResource? softMask = null) =>
        fillOpacity >= 1 && strokeOpacity >= 1 && softMask is null ? null : new GraphicsStateResource(fillOpacity, strokeOpacity, softMask);

    /// <inheritdoc/>
    public override (string Dictionary, byte[]? Stream) Write(DrawingObjectWriter writer)
    {
        var sb = new StringBuilder("<< /Type /ExtGState");
        if (FillOpacity < 1) sb.Append(" /ca ").Append(PdfNumber.Format(FillOpacity));
        if (StrokeOpacity < 1) sb.Append(" /CA ").Append(PdfNumber.Format(StrokeOpacity));
        if (SoftMask is not null)
            sb.Append(" /SMask << /Type /Mask /S /Luminosity /G ").Append(new PdfIndirectReference(writer.ObjectFor(SoftMask))).Append(" >>");
        sb.Append(" >>");
        return (sb.ToString(), null);
    }

    #endregion

    #endregion

    #region Properties, Indexers

    /// <inheritdoc/>
    public override string? Category => "ExtGState";

    /// <summary>
    /// Gets the fill opacity, from 0 to 1.
    /// </summary>
    public double FillOpacity { get; }

    /// <inheritdoc/>
    public override string Key => "gs:" + PdfNumber.Format(FillOpacity) + ";" + PdfNumber.Format(StrokeOpacity) + ";" + SoftMask?.Key;

    /// <inheritdoc/>
    public override string Prefix => "GS";

    /// <summary>
    /// Gets the luminosity soft mask, or null.
    /// </summary>
    public DrawingResource? SoftMask { get; }

    /// <summary>
    /// Gets the stroke opacity, from 0 to 1.
    /// </summary>
    public double StrokeOpacity { get; }

    #endregion
}
