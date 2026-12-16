namespace UnlimitedPDF.Models.Internal.Drawing;

/// <summary>
/// Writes a public glyph run (AC-11, AC-12): positioned glyph codes in a TJ array, each glyph recorded with its
/// cluster's text for the font's ToUnicode map, and an <c>/ActualText</c> span when the glyphs alone would not copy
/// back as the run's text.
/// </summary>
internal static class GlyphRunSyntax
{
    #region Methods

    #region Public Methods

    /// <summary>
    /// Returns, for each glyph, the TJ spacing number that moves the pen from where the previous glyph's width leaves
    /// it to the glyph's position, in 1/1000 em, rounded as written. The draw call works them out, so a run whose
    /// positions are not finite is refused there (D-010).
    /// </summary>
    /// <param name="font">The font.</param>
    /// <param name="fontSize">The font size, in points.</param>
    /// <param name="run">The glyphs.</param>
    /// <returns>The spacing numbers, or null when a position is not finite.</returns>
    public static double[]? Adjustments(PdfFont font, double fontSize, PdfGlyphRun run)
    {
        double unitsPerEm = font.Font.UnitsPerEm;
        var adjustments = new double[run.GlyphIds.Count];
        double pen = 0;    // where the last glyph's width leaves the pen, in 1/1000 em
        double origin = 0; // the next glyph's pen position from the caller's advances, in points
        for (int i = 0; i < adjustments.Length; i++)
        {
            double target = (origin + run.OffsetsX[i]) * 1000 / fontSize;
            adjustments[i] = Math.Round(pen - target, 3);
            if (!double.IsFinite(target) || !double.IsFinite(adjustments[i]) || DrawingNumber.IsTooLarge(adjustments[i])) return null;
            pen = target + Math.Round(font.Instance.Advance(run.GlyphIds[i]) * 1000.0 / unitsPerEm);
            origin += run.Advances[i];
        }
        return adjustments;
    }

    /// <summary>
    /// Appends the text object that draws <paramref name="run"/> with its first glyph's pen at (x, y).
    /// </summary>
    /// <param name="adjustments">The run's spacing numbers, from <see cref="Adjustments"/>.</param>
    /// <param name="flip">Whether the surface's y-axis goes down, so the text is flipped back to stay upright.</param>
    public static void Append(StringBuilder sb, PageDrawSink sink, PdfFont font, double fontSize, PdfGlyphRun run, double[] adjustments, double x, double y, bool flip)
    {
        var used = sink.FaceGlyphs(font, out string resource);
        // A glyph that stands for no text has no entry in the font's map, which viewers copy differently, so a run
        // with one copies through its ActualText too.
        var (readBack, unmapped) = Record(font, run, used);
        bool span = unmapped || readBack != run.Text;
        if (span) sb.Append(HtmlOperators.ActualTextBegin(run.Text)).Append('\n');

        // BT/ET = text object, Tf = font and size, Tm = text position, TJ = show glyphs with spacing, Ts = rise
        sb.Append("BT /").Append(resource).Append(' ').Append(PdfNumber.Format(fontSize)).Append(" Tf 1 0 0 ")
          .Append(flip ? "-1 " : "1 ").Append(PdfNumber.Format(x)).Append(' ').Append(PdfNumber.Format(y)).Append(" Tm\n");

        double rise = 0;
        bool open = false;
        for (int i = 0; i < run.GlyphIds.Count; i++)
        {
            double offsetY = run.OffsetsY[i];
            if (offsetY != rise)
            {
                if (open) { sb.Append("] TJ\n"); open = false; }
                rise = offsetY;
                sb.Append(PdfNumber.Format(rise)).Append(" Ts\n");
            }
            if (open) sb.Append(' ');
            else { sb.Append('['); open = true; }

            double adjust = adjustments[i];
            if (Math.Abs(adjust) >= 0.001) sb.Append(PdfNumber.Format(adjust)).Append(' ');
            TextPipeline.AppendGlyphId(sb.Append('<'), run.GlyphIds[i]).Append('>');
        }
        if (open) sb.Append("] TJ\n");
        if (rise != 0) sb.Append("0 Ts\n");
        sb.Append("ET\n");
        if (span) sb.Append("EMC\n"); // EMC = end marked content
    }

    #endregion

    #region Private Methods

    // Records each glyph with the text the text pipeline gives it (its own character where the font maps one, else
    // its cluster's remaining characters, or none for a later glyph of its cluster) and returns what the glyphs read
    // back as, in drawing order. A glyph keeps the first text drawn for it in the save, empty included: every glyph
    // goes in the font's subset and widths, and an earlier run keeps copying as it was written (AC-11, AC-12).
    private static (string ReadBack, bool Unmapped) Record(PdfFont font, PdfGlyphRun run, Dictionary<int, string> used)
    {
        var glyphs = new ShapedGlyph[run.GlyphIds.Count];
        for (int i = 0; i < glyphs.Length; i++) glyphs[i] = new ShapedGlyph(run.GlyphIds[i], run.Clusters[i], 0, 0, 0);
        var texts = TextPipeline.GlyphTexts(font, new ShapedRun(glyphs, 0), run.Text, new List<ActualTextSpan>());

        var readBack = new StringBuilder();
        bool unmapped = false;
        for (int i = 0; i < glyphs.Length; i++)
        {
            used.TryAdd(glyphs[i].Glyph, texts[i]);
            string meaning = used[glyphs[i].Glyph];
            unmapped |= meaning.Length == 0;
            readBack.Append(meaning);
        }
        return (readBack.ToString(), unmapped);
    }

    #endregion

    #endregion
}
