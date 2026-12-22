namespace UnlimitedPDF;

/// <summary>
/// A run of glyphs a layout engine has already chosen and placed, for
/// <see cref="PdfPageDrawing.DrawGlyphs(PdfFont, double, PdfGlyphRun, double, double, PdfColor, double)"/>: each
/// glyph's ID in the font, its advance and offsets in points, and the cluster it belongs to in the run's text, so the
/// drawn text copies and searches as that text. A run is immutable: its lists are copied.
/// </summary>
public sealed class PdfGlyphRun
{
    #region Constructors and Finalizers

    /// <summary>
    /// Creates a glyph run.
    /// </summary>
    /// <param name="glyphIds">The glyph IDs in the font, in drawing order (left to right).</param>
    /// <param name="advances">How far each glyph moves the pen to the right, in points.</param>
    /// <param name="text">The text the run stands for, in reading order.</param>
    /// <param name="clusters">For each glyph, the index in <paramref name="text"/> (in UTF-16 code units) where its
    /// cluster starts; glyphs of one cluster share it. A cluster's text runs to the next larger cluster index.</param>
    /// <param name="offsetsX">Each glyph's move to the right from its pen position, in points, or null for none.</param>
    /// <param name="offsetsY">Each glyph's move up from the baseline, in points, or null for none.</param>
    /// <exception cref="ArgumentNullException"><paramref name="glyphIds"/>, <paramref name="advances"/>,
    /// <paramref name="text"/>, or <paramref name="clusters"/> is null.</exception>
    /// <exception cref="ArgumentException">A list does not have one entry per glyph, the run has glyphs but no text,
    /// or no glyph's cluster starts at the beginning of the text, which would leave its first characters to no
    /// glyph.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A glyph ID is negative or above 65,535, an advance or offset is
    /// not finite or is past 2,147,483,647, or a cluster index is outside the text.</exception>
    [AddedVersion("1.3.0")]
    [Description("Creates a run of chosen and placed glyphs with the text they stand for.")]
    public PdfGlyphRun(IEnumerable<int> glyphIds, IEnumerable<double> advances, string text, IEnumerable<int> clusters, IEnumerable<double>? offsetsX = null, IEnumerable<double>? offsetsY = null)
    {
        if (glyphIds is null) throw new ArgumentNullException(nameof(glyphIds));
        if (advances is null) throw new ArgumentNullException(nameof(advances));
        if (clusters is null) throw new ArgumentNullException(nameof(clusters));
        Text = text ?? throw new ArgumentNullException(nameof(text));

        GlyphIds = Array.AsReadOnly(glyphIds.ToArray());
        int count = GlyphIds.Count;
        Advances = Same(advances.ToArray(), count, nameof(advances));
        Clusters = Same(clusters.ToArray(), count, nameof(clusters));
        OffsetsX = Same(offsetsX?.ToArray() ?? new double[count], count, nameof(offsetsX));
        OffsetsY = Same(offsetsY?.ToArray() ?? new double[count], count, nameof(offsetsY));

        for (int i = 0; i < count; i++)
        {
            if (GlyphIds[i] < 0 || GlyphIds[i] > ushort.MaxValue)
                throw new ArgumentOutOfRangeException(nameof(glyphIds), GlyphIds[i], "A glyph ID must be from 0 to 65,535.");
            if (Clusters[i] < 0 || Clusters[i] > text.Length)
                throw new ArgumentOutOfRangeException(nameof(clusters), Clusters[i], "A cluster index must be inside the text.");
            DrawingNumber.Ensure(Advances[i], nameof(advances));
            DrawingNumber.Ensure(OffsetsX[i], nameof(offsetsX));
            DrawingNumber.Ensure(OffsetsY[i], nameof(offsetsY));
        }
        // Every character belongs to a glyph, so the drawn text copies and searches as the run's text (AC-11, D-010).
        if (count > 0 && text.Length == 0) throw new ArgumentException("A run with glyphs needs the text they stand for.", nameof(text));
        if (count > 0 && Clusters.Min() != 0)
            throw new ArgumentException("A cluster must start at index 0, so the text's first characters belong to a glyph.", nameof(clusters));
    }

    #endregion

    #region Methods

    #region Private Methods

    private static IReadOnlyList<T> Same<T>(T[] values, int count, string paramName)
    {
        if (values.Length != count)
            throw new ArgumentException($"The list has {values.Length} entries; the run has {count} glyphs.", paramName);
        return Array.AsReadOnly(values);
    }

    #endregion

    #endregion

    #region Properties, Indexers

    /// <summary>
    /// Gets each glyph's advance, in points.
    /// </summary>
    [AddedVersion("1.3.0")]
    [Description("Gets each glyph's advance, in points.")]
    public IReadOnlyList<double> Advances { get; }

    /// <summary>
    /// Gets each glyph's cluster start in the text.
    /// </summary>
    [AddedVersion("1.3.0")]
    [Description("Gets each glyph's cluster start in the text.")]
    public IReadOnlyList<int> Clusters { get; }

    /// <summary>
    /// Gets the glyph IDs, in drawing order.
    /// </summary>
    [AddedVersion("1.3.0")]
    [Description("Gets the glyph IDs, in drawing order.")]
    public IReadOnlyList<int> GlyphIds { get; }

    /// <summary>
    /// Gets each glyph's move to the right, in points.
    /// </summary>
    [AddedVersion("1.3.0")]
    [Description("Gets each glyph's move to the right, in points.")]
    public IReadOnlyList<double> OffsetsX { get; }

    /// <summary>
    /// Gets each glyph's move up from the baseline, in points.
    /// </summary>
    [AddedVersion("1.3.0")]
    [Description("Gets each glyph's move up from the baseline, in points.")]
    public IReadOnlyList<double> OffsetsY { get; }

    /// <summary>
    /// Gets the text the run stands for, in reading order.
    /// </summary>
    [AddedVersion("1.3.0")]
    [Description("Gets the text the run stands for, in reading order.")]
    public string Text { get; }

    #endregion
}
