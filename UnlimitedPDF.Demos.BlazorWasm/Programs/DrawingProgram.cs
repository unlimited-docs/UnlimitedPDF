// Drawing: paths, a gradient, a clipped picture, opacity, a pattern, and a glyph run.
// A complete console program: it writes drawing.pdf.
//
// Run it:
//   1. dotnet new console -n DrawingExample
//   2. cd DrawingExample
//   3. dotnet add package UnlimitedPDF
//   4. Replace everything in Program.cs with this code.
//   5. Save these files in the DrawingExample folder, next to Program.cs:
//        https://unlimitedpdf.dev/images/dock.jpg
//        https://unlimitedpdf.dev/fonts/NotoSans-Regular.ttf
//   6. dotnet run
// Then open drawing.pdf in the DrawingExample folder.

using UnlimitedPDF;

namespace DrawingExample;

public static class Program
{
    public static void Main()
    {
        // The sample data: change it, run again, and open drawing.pdf.
        double width = 440;
        double height = 340;
        var start = PdfColor.FromHex("#ff7a00");
        var end = PdfColor.FromHex("#6a00a8");
        double opacity = 0.7;
        bool clipToCircle = true;
        bool showPattern = true;

        var picture = PdfImage.FromFile("dock.jpg");
        var font = PdfFont.FromFile("NotoSans-Regular.ttf");

        // Any page size, in points (1/72 inch). The top-left origin measures y downward.
        var document = new PdfDocument { Title = "Drawing demo", Language = "en" };
        var drawing = document.AddPage(width, height).GetDrawing(PdfDrawingOrigin.TopLeft);

        // A banner filled with a linear gradient from one side to the other.
        var stops = new[] { new PdfGradientStop(0, start), new PdfGradientStop(1, end) };
        drawing.Fill(new PdfPath().AddRectangle(24, 24, width - 48, 72),
            new PdfLinearGradient(24, 0, width - 24, 0, stops));

        // A word drawn as a glyph run: the glyph ids and advances (in font units) a text
        // shaper gives for Noto Sans; other fonts number their glyphs differently.
        double size = 40;
        int[] glyphIds = { 39, 85, 68, 90, 81 }; // D r a w n
        double[] advances = new[] { 730, 413, 561, 786, 618 }
            .Select(units => units * size / 1000).ToArray();
        var run = new PdfGlyphRun(glyphIds, advances, "Drawn", new[] { 0, 1, 2, 3, 4 });
        drawing.DrawGlyphs(font, size, run, 44, 74, PdfColor.White);

        // A picture, clipped to a circle when asked; Restore ends the clip.
        drawing.Save();
        if (clipToCircle) drawing.Clip(new PdfPath().AddEllipse(24, 116, 140, 140));
        drawing.DrawImage(picture, 24, 116, 186, 140);
        drawing.Restore();

        // Two circles that overlap: with opacity below 1, the first shows through the second.
        drawing.Fill(new PdfPath().AddEllipse(width - 220, 116, 110, 110), start, opacity);
        drawing.Fill(new PdfPath().AddEllipse(width - 160, 146, 110, 110), end, opacity);

        // A curve stroked with a round, dashed line.
        var curve = new PdfPath().MoveTo(width - 220, 280)
            .CurveTo(width - 170, 240, width - 110, 320, width - 40, 270);
        drawing.Stroke(curve, PdfColor.FromRgb(40, 40, 40),
            new PdfStrokeStyle { Width = 3, Cap = PdfLineCap.Round, Dash = new[] { 8.0, 6.0 } });

        // A strip filled with a hatch: one 10 x 10 cell, tiled.
        if (showPattern)
        {
            var gray = PdfColor.FromRgb(90, 90, 90);
            var hatch = new PdfTilingPattern(10, 10, cell =>
                cell.Stroke(new PdfPath().MoveTo(0, 10).LineTo(10, 0), gray));
            drawing.Fill(new PdfPath().AddRectangle(24, height - 52, width - 48, 28), hatch);
        }

        document.Save("drawing.pdf");
        Console.WriteLine($"Wrote {Path.GetFullPath("drawing.pdf")}");
    }
}
