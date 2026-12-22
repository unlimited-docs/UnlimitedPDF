using UnlimitedPDF.Demos.BlazorWasm.Samples.Inputs;
using UnlimitedPDF;

namespace UnlimitedPDF.Demos.BlazorWasm.Samples;

/// <summary>
/// Drawing: a page of any size with paths, a gradient, a clipped picture, shapes with opacity, a pattern, and a word
/// drawn as a glyph run.
/// </summary>
public static class DrawingSample
{
    #region Methods

    #region Public Methods

    /// <summary>
    /// Builds the document.
    /// </summary>
    /// <param name="input">The demo options.</param>
    /// <param name="picture">The picture to draw.</param>
    /// <param name="font">Noto Sans, whose glyph ids the glyph run uses; without it the word is left out.</param>
    /// <returns>The document, ready to save.</returns>
    public static PdfDocument Build(DrawingInput input, PdfImage picture, PdfFont? font)
    {
        // Any page size, in points (1/72 inch). The top-left origin measures y downward, as layout engines do.
        double width = Math.Clamp(input.PageWidth, 320, 1440);
        double height = Math.Clamp(input.PageHeight, 320, 1440);
        var document = new PdfDocument { Title = "Drawing demo", Language = "en" };
        var drawing = document.AddPage(width, height).GetDrawing(PdfDrawingOrigin.TopLeft);
        var defaults = new DrawingInput();
        var start = ColorOf(input.StartColor, PdfColor.FromHex(defaults.StartColor));
        var end = ColorOf(input.EndColor, PdfColor.FromHex(defaults.EndColor));

        // A banner filled with a linear gradient from one side to the other.
        drawing.Fill(new PdfPath().AddRectangle(24, 24, width - 48, 72),
            new PdfLinearGradient(24, 0, width - 24, 0, new[] { new PdfGradientStop(0, start), new PdfGradientStop(1, end) }));

        // A word drawn as a glyph run: the glyph ids and advances (in font units) a text shaper gives for Noto Sans;
        // other fonts number their glyphs differently.
        double size = 40;
        int[] glyphIds = { 39, 85, 68, 90, 81 }; // D r a w n
        double[] advances = new[] { 730, 413, 561, 786, 618 }.Select(units => units * size / 1000).ToArray();
        if (font is not null)
            drawing.DrawGlyphs(font, size, new PdfGlyphRun(glyphIds, advances, "Drawn", new[] { 0, 1, 2, 3, 4 }), 44, 74, PdfColor.White);

        // A picture, clipped to a circle when asked; Restore ends the clip.
        drawing.Save();
        if (input.ClipToCircle) drawing.Clip(new PdfPath().AddEllipse(24, 116, 140, 140));
        drawing.DrawImage(picture, 24, 116, 186, 140);
        drawing.Restore();

        // Two circles that overlap: with opacity below 100%, the first shows through the second.
        double opacity = Math.Clamp(input.OpacityPercent, 0, 100) / 100.0;
        drawing.Fill(new PdfPath().AddEllipse(width - 220, 116, 110, 110), start, opacity);
        drawing.Fill(new PdfPath().AddEllipse(width - 160, 146, 110, 110), end, opacity);

        // A curve stroked with a round, dashed line.
        drawing.Stroke(new PdfPath().MoveTo(width - 220, 280).CurveTo(width - 170, 240, width - 110, 320, width - 40, 270),
            PdfColor.FromRgb(40, 40, 40), new PdfStrokeStyle { Width = 3, Cap = PdfLineCap.Round, Dash = new[] { 8.0, 6.0 } });

        // A strip filled with a hatch: one 10 x 10 cell, tiled.
        if (input.ShowPattern)
        {
            var hatch = new PdfTilingPattern(10, 10, cell =>
                cell.Stroke(new PdfPath().MoveTo(0, 10).LineTo(10, 0), PdfColor.FromRgb(90, 90, 90)));
            drawing.Fill(new PdfPath().AddRectangle(24, height - 52, width - 48, 28), hatch);
        }

        return document;
    }

    #endregion

    #region Private Methods

    private static PdfColor ColorOf(string hex, PdfColor fallback)
    {
        try
        {
            return PdfColor.FromHex(hex);
        }
        catch (ArgumentException)
        {
            return fallback;
        }
    }

    #endregion

    #endregion
}
