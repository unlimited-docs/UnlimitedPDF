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
    /// Appends the text object that draws <paramref name="run"/> with its first glyph's pen at (x, y).
    /// </summary>
    /// <param name="flip">Whether the surface's y-axis goes down, so the text is flipped back to stay upright.</param>
    public static void Append(StringBuilder sb, PageDrawSink sink, PdfFont font, double fontSize, PdfGlyphRun run, double x, double y, bool flip)
    {
        var used = sink.FaceGlyphs(font, out string resource);
        bool span = Record(font, run, used) != run.Text;
        if (span) sb.Append(HtmlOperators.ActualTextBegin(run.Text)).Append('\n');

        // BT/ET = text object, Tf = font and size, Tm = text position, TJ = show glyphs with spacing, Ts = rise
        sb.Append("BT /").Append(resource).Append(' ').Append(PdfNumber.Format(fontSize)).Append(" Tf 1 0 0 ")
          .Append(flip ? "-1 " : "1 ").Append(PdfNumber.Format(x)).Append(' ').Append(PdfNumber.Format(y)).Append(" Tm\n");

        double unitsPerEm = font.Font.UnitsPerEm;
        double pen = 0;    // where the last glyph's width leaves the pen, in 1/1000 em
        double origin = 0; // the next glyph's pen position from the caller's advances, in points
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

            double target = (origin + run.OffsetsX[i]) * 1000 / fontSize;
            double adjust = Math.Round(pen - target, 3);
            if (Math.Abs(adjust) >= 0.001) sb.Append(PdfNumber.Format(adjust)).Append(' ');
            TextPipeline.AppendGlyphId(sb.Append('<'), run.GlyphIds[i]).Append('>');
            pen = target + Math.Round(font.Instance.Advance(run.GlyphIds[i]) * 1000.0 / unitsPerEm);
            origin += run.Advances[i];
        }
        if (open) sb.Append("] TJ\n");
        if (rise != 0) sb.Append("0 Ts\n");
        sb.Append("ET\n");
        if (span) sb.Append("EMC\n"); // EMC = end marked content
    }

    #endregion

    #region Private Methods

    // Records each glyph with the text the text pipeline gives it (its own character where the font maps one, else
    // its cluster's remaining characters; a glyph keeps the first text drawn for it) and returns what the glyphs read
    // back as, in drawing order.
    private static string Record(PdfFont font, PdfGlyphRun run, Dictionary<int, string> used)
    {
        var glyphs = new ShapedGlyph[run.GlyphIds.Count];
        for (int i = 0; i < glyphs.Length; i++) glyphs[i] = new ShapedGlyph(run.GlyphIds[i], run.Clusters[i], 0, 0, 0);
        var texts = TextPipeline.GlyphTexts(font, new ShapedRun(glyphs, 0), run.Text, new List<ActualTextSpan>());

        var readBack = new StringBuilder();
        for (int i = 0; i < glyphs.Length; i++)
        {
            // A glyph with no text of its own (a later glyph of its cluster) gives no meaning to keep, so a later run
            // can still map it; what it reads back as is the meaning it already has, if any.
            if (texts[i].Length > 0) used.TryAdd(glyphs[i].Glyph, texts[i]);
            if (used.TryGetValue(glyphs[i].Glyph, out string? meaning)) readBack.Append(meaning);
        }
        return readBack.ToString();
    }

    #endregion

    #endregion
}
