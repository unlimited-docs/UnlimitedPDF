using UnlimitedPDF;

namespace UnlimitedPDF.Tests.Html;

/// <summary>
/// Page orientation in one-call HTML conversion (WR-045): the option gives the document a caller would build by hand,
/// from every entry point, and until it is set the page size keeps its own shape. TS numbers are the story's scenarios.
/// </summary>
public class HtmlOrientationTests
{
    #region Fields and Constants

    private const string A4Landscape = "[0 0 841.89 595.28]";
    private const string A4Portrait = "[0 0 595.28 841.89]";
    private const string Word = "1234567890";

    #endregion

    #region Methods

    #region Public Methods

    [Fact]
    public async Task Every_entry_point_converts_to_landscape_pages()
    {
        // TS-24.
        string folder = Directory.CreateTempSubdirectory("orientation-").FullName;
        try
        {
            var options = new PdfHtmlConvertOptions { PageOrientation = PdfPageOrientation.Landscape };
            string file = Path.Combine(folder, "a.pdf"), fileAsync = Path.Combine(folder, "b.pdf");
            using var stream = new MemoryStream();
            using var streamAsync = new MemoryStream();

            PdfOperations.ConvertHtml(Html("<p>Report</p>"), file, options);
            await PdfOperations.ConvertHtmlAsync(Html("<p>Report</p>"), fileAsync, options);
            PdfOperations.ConvertHtml(Html("<p>Report</p>"), stream, options);
            await PdfOperations.ConvertHtmlAsync(Html("<p>Report</p>"), streamAsync, options);

            byte[] expected = File.ReadAllBytes(file);
            Assert.Equal(new[] { A4Landscape }, Boxes(expected));
            Assert.Equal(expected, File.ReadAllBytes(fileAsync));
            Assert.Equal(expected, stream.ToArray());
            Assert.Equal(expected, streamAsync.ToArray());
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void Long_html_with_a_wide_table_fills_landscape_pages_like_a_document_built_by_hand()
    {
        // TS-25: the table is wider than a portrait body (523 points) and fits a landscape one.
        var rows = string.Concat(Enumerable.Range(1, 80).Select(i =>
            $"<tr><td style=\"width: 350pt\">Item {i}</td><td style=\"width: 350pt\">Value {i}</td></tr>"));
        string source = "<style>body { margin: 0 } table { border-collapse: collapse } td { padding: 0; background-color: #dddddd }</style>"
            + $"<table style=\"width: 700pt\">{rows}</table>"
            + "<p style=\"margin: 0; font-family: Helvetica; font-size: 10pt\">" + string.Join(" ", Enumerable.Repeat(Word, 60)) + "</p>";
        byte[] converted = Convert(source, new PdfHtmlConvertOptions { PageOrientation = PdfPageOrientation.Landscape });

        var byHand = new PdfDocument(PdfPageSize.A4, PdfPageOrientation.Landscape) { MarginTop = 36, MarginBottom = 36, MarginLeft = 36, MarginRight = 36 };
        byHand.Body.AddHtml(Html(source));

        Assert.Equal(PdfPageReader.SaveBytes(byHand), converted);
        var pages = PdfPageReader.Read(converted);
        Assert.True(pages.Count > 1, "the table continues onto more pages");
        Assert.All(pages, page =>
        {
            Assert.Equal(A4Landscape, page.MediaBox);
            Assert.All(page.LayoutTexts(), text => Assert.InRange(text.Baseline, 36, 595.28 - 36));
            var cells = page.LayoutRectangles();
            Assert.InRange(cells.Max(cell => cell.X + cell.Width), 730, 841.89 - 36);
        });
        Assert.Equal(160, pages.Sum(page => page.LayoutTexts().Count(text => !text.Text.Contains(Word, StringComparison.Ordinal))));

        // The paragraph wraps, at the landscape width: ten digits of 10 point Helvetica are 55.6 wide and a space 2.78,
        // so 13 words fit in 769.89 and 9 in a portrait body's 523.28.
        var lines = pages.SelectMany(page => page.LayoutTexts()).Where(text => text.Text.Contains(Word, StringComparison.Ordinal)).ToList();
        Assert.Equal(new[] { 13, 13, 13, 13, 8 }, lines.Select(line => line.Text.Trim().Split(' ').Length));
    }

    [Fact]
    public void Ledger_stays_wide_until_an_orientation_is_chosen()
    {
        // TS-44.
        const string wide = "[0 0 1224 792]", tall = "[0 0 792 1224]";
        var options = new PdfHtmlConvertOptions { PageSize = PdfPageSize.Ledger };
        Assert.Equal(PdfPageOrientation.Landscape, options.PageOrientation);
        Assert.Equal(new[] { wide }, Boxes(Convert("<p>x</p>", options)));

        options.PageOrientation = PdfPageOrientation.Portrait;
        Assert.Equal(new[] { tall }, Boxes(Convert("<p>x</p>", options)));

        options.PageOrientation = PdfPageOrientation.Landscape;
        Assert.Equal(new[] { wide }, Boxes(Convert("<p>x</p>", options)));

        Assert.Equal(PdfPageOrientation.Portrait, new PdfHtmlConvertOptions().PageOrientation);
        Assert.Equal(new[] { A4Portrait }, Boxes(Convert("<p>x</p>", null)));
    }

    [Fact]
    public void A_css_page_rule_does_not_turn_the_page()
    {
        // D-010: @page stays outside the supported CSS (WR-038).
        var options = new PdfHtmlLoadOptions { FailOnWarning = false };
        var html = PdfHtml.FromString("<style>@page { size: A4 landscape }</style><p>x</p>", options);
        using var stream = new MemoryStream();

        PdfOperations.ConvertHtml(html, stream);

        Assert.Equal(new[] { A4Portrait }, Boxes(stream.ToArray()));
    }

    [Fact]
    public void An_undefined_orientation_is_refused_and_keeps_the_choice()
    {
        // TS-35 for the option.
        var options = new PdfHtmlConvertOptions { PageOrientation = PdfPageOrientation.Landscape };

        Assert.Equal("value", Assert.Throws<ArgumentOutOfRangeException>(() => options.PageOrientation = (PdfPageOrientation)5).ParamName);

        Assert.Equal(PdfPageOrientation.Landscape, options.PageOrientation);
    }

    #endregion

    #region Private Methods

    private static IReadOnlyList<string> Boxes(byte[] pdf) => PdfPageReader.Read(pdf).Select(page => page.MediaBox).ToList();

    private static byte[] Convert(string html, PdfHtmlConvertOptions? options)
    {
        using var stream = new MemoryStream();
        PdfOperations.ConvertHtml(Html(html), stream, options);
        byte[] bytes = stream.ToArray();
        PdfStructureChecker.AssertValid(bytes);
        return bytes;
    }

    private static PdfHtml Html(string html) => PdfHtml.FromString(html);

    #endregion

    #endregion
}
