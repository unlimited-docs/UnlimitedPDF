using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using UnlimitedPDF.Tests.Rendering;

namespace UnlimitedPDF.Tests;

/// <summary>
/// The "Drawing" example in docs/guides/drawing.md and nuget/README.md compiles and runs as written, and the guide and
/// the package readme show the same section (AC-28, PR-012, QF-26112603).
/// </summary>
public sealed class ReadmeDrawingExampleTests : IDisposable
{
    #region Fields and Constants

    private readonly string _root = Path.Combine(Path.GetTempPath(), $"readme-drawing-{Guid.NewGuid():N}");

    #endregion

    #region Methods

    #region Public Methods

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void Readme_drawing_sample_runs_as_written()
    {
        // The readme's code, with its relative paths resolved under a temporary folder; the photo is generated (PR-011)
        // and the font is the demo app's Noto Sans (FD-016).
        Directory.CreateDirectory(_root);
        File.WriteAllBytes(Path.Combine(_root, "photo.jpg"), new JpegBuilder { Width = 120, Height = 90 }.Build());
        File.Copy(Path.Combine(Fixtures.DemoWebRoot(), "fonts", "NotoSans-Regular.ttf"), Path.Combine(_root, "NotoSans-Regular.ttf"));
        string At(string path) => Path.Combine(_root, path);

        var document = new PdfDocument
        {
            Title = "Spring poster",
            Author = "Design team",
            Language = "en-US",
        };

        // A page of an exact size, in points (1/72 inch), measured from its top-left corner.
        var page = document.AddPage(440, 340);
        var drawing = page.GetDrawing(PdfDrawingOrigin.TopLeft);

        // A banner filled with a gradient from orange to purple.
        var orange = PdfColor.FromRgb(255, 122, 0);
        var purple = PdfColor.FromRgb(106, 0, 168);
        drawing.Fill(new PdfPath().AddRectangle(24, 24, 392, 72), new PdfLinearGradient(24, 0, 416, 0, new[]
        {
            new PdfGradientStop(0, orange),
            new PdfGradientStop(1, purple),
        }));

        // A word as a glyph run: the glyph IDs and advances a layout engine chose for "Drawn" in this
        // NotoSans-Regular.ttf file; other fonts number their glyphs differently.
        var font = PdfFont.FromFile(At("NotoSans-Regular.ttf"));
        double[] advances = new double[] { 730, 413, 561, 786, 618 }.Select(units => units * 40 / 1000).ToArray();
        var run = new PdfGlyphRun(new[] { 39, 85, 68, 90, 81 }, advances, "Drawn", new[] { 0, 1, 2, 3, 4 });
        drawing.DrawGlyphs(font, 40, run, 44, 74, PdfColor.White);

        // A photo cropped to a circle: the clip lasts until the matching Restore.
        drawing.Save();
        drawing.Clip(new PdfPath().AddEllipse(24, 116, 140, 140));
        drawing.DrawImage(PdfImage.FromFile(At("photo.jpg")), 24, 116, 186, 140);
        drawing.Restore();

        // Two circles at 70% opacity, so the overlap shows both colours.
        drawing.Fill(new PdfPath().AddEllipse(230, 116, 110, 110), orange, opacity: 0.7);
        drawing.Fill(new PdfPath().AddEllipse(290, 146, 110, 110), purple, opacity: 0.7);

        // A square turned 45 degrees around its centre; Restore ends the turn.
        drawing.Save();
        drawing.Rotate(45, 380, 60);
        drawing.Fill(new PdfPath().AddRectangle(366, 46, 28, 28), PdfColor.White, opacity: 0.8);
        drawing.Restore();

        // A dashed curve with round ends.
        var dashed = new PdfStrokeStyle { Width = 2, Cap = PdfLineCap.Round, Dash = new[] { 6.0, 4.0 } };
        drawing.Stroke(new PdfPath().MoveTo(230, 282).CurveTo(280, 250, 350, 300, 410, 266), PdfColor.Black, dashed);

        // A strip filled with a hatch: the cell is drawn once and repeated.
        var gray = PdfColor.FromRgb(90, 90, 90);
        var hatch = new PdfTilingPattern(10, 10, cell => cell.Stroke(new PdfPath().MoveTo(0, 10).LineTo(10, 0), gray));
        drawing.Fill(new PdfPath().AddRectangle(24, 292, 392, 24), hatch);

        document.Save(At("drawing.pdf"));

        byte[] pdf = File.ReadAllBytes(At("drawing.pdf"));
        string file = Encoding.Latin1.GetString(pdf);
        Assert.Single(PdfFile.FromBytes(pdf).Pages);
        Assert.Contains("/Lang (en-US)", file, StringComparison.Ordinal);
        Assert.Contains("/DisplayDocTitle true", file, StringComparison.Ordinal);
        Assert.Contains(Convert.ToHexString(Encoding.ASCII.GetBytes("Spring poster")), file, StringComparison.OrdinalIgnoreCase);

        // The page is drawn whole, at its own size, with every kind of paint the example uses.
        var rendered = RenderTestFiles.RenderFirst(pdf);
        Assert.True(rendered.IsDrawn, rendered.Reason);
        Assert.Contains("viewBox=\"0 0 440 340\"", rendered.Svg, StringComparison.Ordinal);
        Assert.Contains("<linearGradient", rendered.Svg, StringComparison.Ordinal);
        Assert.Contains("<pattern", rendered.Svg, StringComparison.Ordinal);
        Assert.Contains("<clipPath", rendered.Svg, StringComparison.Ordinal);
        Assert.Contains("fill-opacity=\"0.7\"", rendered.Svg, StringComparison.Ordinal);
        Assert.Contains("stroke-dasharray", rendered.Svg, StringComparison.Ordinal);
    }

    [Fact]
    public void The_drawing_guide_matches_the_package_readme_section_after_fonts()
    {
        string guide = RepositoryDocs.GuideBody("drawing.md");
        string nuget = RepositoryDocs.Read(Path.Combine("nuget", "README.md"));

        Assert.Equal(RepositoryDocs.WithoutLinkTargets(RepositoryDocs.SectionBody(nuget, "## Drawing")), RepositoryDocs.WithoutLinkTargets(guide));
        Assert.Contains("var drawing = page.GetDrawing(PdfDrawingOrigin.TopLeft);", guide, StringComparison.Ordinal);
        Assert.Contains("drawing.DrawImage(PdfImage.FromFile(\"photo.jpg\"), 24, 116, 186, 140);", guide, StringComparison.Ordinal);
        Assert.Contains("document.Save(\"drawing.pdf\");", guide, StringComparison.Ordinal);
        Assert.Contains("assets/derived/readme/drawing.jpg", guide, StringComparison.Ordinal);
        Assert.True(File.Exists(RepositoryFile(Path.Combine("assets", "derived", "readme", "drawing.jpg"))));
        Assert.Contains("(docs/guides/drawing.md)", RepositoryDocs.Read("README.md"), StringComparison.Ordinal);
        Assert.Contains("(drawing.md)", RepositoryDocs.Read(Path.Combine("docs", "guides", "README.md")), StringComparison.Ordinal);
        Assert.Contains("See [Drawing](docs/guides/drawing.md)", RepositoryDocs.SectionBody(RepositoryDocs.Read("CHANGELOG.md"), "## 1.3.0"), StringComparison.Ordinal);
        Assert.Contains("- [Drawing](#drawing)", nuget, StringComparison.Ordinal);

        // D-029: the readmes reach readers before 1.3.0 is on NuGet, so they say which version brings drawing; D-026:
        // the guide says a pattern cell can't draw glyph runs.
        Assert.StartsWith("Available from UnlimitedPDF 1.3.0.\n", guide.TrimStart('\n'), StringComparison.Ordinal);
        Assert.Contains("| Drawing (from 1.3.0) |", RepositoryDocs.Read("README.md"), StringComparison.Ordinal);
        Assert.Contains("| [Drawing](drawing.md) (from 1.3.0) |", RepositoryDocs.Read(Path.Combine("docs", "guides", "README.md")), StringComparison.Ordinal);
        Assert.Contains("glyph runs can't be drawn in a cell", guide, StringComparison.Ordinal);
        Assert.True(nuget.IndexOf("## Fonts and languages", StringComparison.Ordinal) < nuget.IndexOf("## Drawing", StringComparison.Ordinal));
    }

    [Fact]
    public void Font_collections_and_the_embedding_permission_query_say_they_come_in_1_3_0()
    {
        // D-042: the font features that come with this work are labelled like drawing (D-029).
        foreach (var text in new[] { RepositoryDocs.Read(Path.Combine("nuget", "README.md")), RepositoryDocs.Read(Path.Combine("docs", "guides", "fonts-and-languages.md")) })
        {
            Assert.Contains("and, from 1.3.0, one face of a font collection (`.ttc` or `.otc`)", text, StringComparison.Ordinal);
            Assert.Contains("`PdfFont.GetEmbeddingPermission(bytes)` (from 1.3.0)", text, StringComparison.Ordinal);
        }
        Assert.Contains("and, from 1.3.0, one face of a `.ttc` or `.otc` collection)", RepositoryDocs.Read(Path.Combine("UnlimitedPDF.Demos.BlazorWasm", "wwwroot", "llms.txt")), StringComparison.Ordinal);
        Assert.Contains("From 1.3.0, a font collection (.ttc or .otc) loads one face", RepositoryDocs.Read(Path.Combine("UnlimitedPDF.Demos.BlazorWasm", "Samples", "FaqQuestions.cs")), StringComparison.Ordinal);
    }

    [Fact]
    public void The_guide_example_is_the_code_this_test_runs()
    {
        // Every line of the guide's code, with its file names, is a line of the test above (with At(...) around the
        // file names), so the guide can't drift from the code that is compiled and run.
        string guide = RepositoryDocs.GuideBody("drawing.md");
        int start = guide.IndexOf("```cs\n", StringComparison.Ordinal) + "```cs\n".Length;
        string code = guide[start..guide.IndexOf("```", start, StringComparison.Ordinal)];
        string test = File.ReadAllText(ThisFile()).Replace("\r\n", "\n", StringComparison.Ordinal);

        foreach (string line in code.Split('\n').Select(line => line.Trim()).Where(line => line.Length > 0 && line != "using UnlimitedPDF;"))
        {
            string expected = Regex.Replace(line, "\"([\\w-]+\\.(?:jpg|ttf|pdf))\"", "At(\"$1\")");
            Assert.Contains(expected, test, StringComparison.Ordinal);
        }
    }

    #endregion

    #region Private Methods

    private static string RepositoryFile(string relative, [CallerFilePath] string source = "") =>
        Path.Combine(Path.GetDirectoryName(source)!, "..", relative);

    private static string ThisFile([CallerFilePath] string source = "") => source;

    #endregion

    #endregion
}
