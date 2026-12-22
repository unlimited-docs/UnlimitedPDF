using System.Text.RegularExpressions;
using UnlimitedPDF;

namespace UnlimitedPDF.Tests;

/// <summary>
/// Fill and stroke opacity on the drawing surface (AC-04): graphics states written once per document and shared.
/// </summary>
public class DrawingOpacityTests
{
    #region Methods

    #region Public Methods

    [Fact]
    public void A_fill_opacity_sets_a_graphics_state_with_ca()
    {
        var document = new PdfDocument { CompressStreams = false };
        document.AddPage().Drawing.Fill(Square(), PdfColor.Black, opacity: 0.5);

        string file = Text(document);

        Assert.Contains("/GS1 gs\n0 0 0 rg\n", file);
        Assert.Matches(@"<< /Type /ExtGState /ca 0\.5 >>", file);
        Assert.Matches(@"/ExtGState << /GS1 \d+ 0 R >>", file);
    }

    [Fact]
    public void A_stroke_opacity_sets_CA_and_fill_and_stroke_sets_both()
    {
        var document = new PdfDocument { CompressStreams = false };
        var drawing = document.AddPage().Drawing;
        drawing.Stroke(Square(), PdfColor.Black, opacity: 0.25);
        drawing.FillAndStroke(Square(), PdfColor.White, PdfColor.Black, fillOpacity: 0.75, strokeOpacity: 0.5);

        string file = Text(document);

        Assert.Contains("<< /Type /ExtGState /CA 0.25 >>", file);
        Assert.Contains("<< /Type /ExtGState /ca 0.75 /CA 0.5 >>", file);
    }

    [Fact]
    public void Full_opacity_writes_no_graphics_state()
    {
        var document = new PdfDocument { CompressStreams = false };
        document.AddPage().Drawing.Fill(Square(), PdfColor.Black, opacity: 1);

        string file = Text(document);

        Assert.DoesNotContain("ExtGState", file);
        Assert.DoesNotContain(" gs\n", file);
    }

    [Fact]
    public void Zero_opacity_is_allowed_and_written()
    {
        var document = new PdfDocument { CompressStreams = false };
        document.AddPage().Drawing.Fill(Square(), PdfColor.Black, opacity: 0);

        Assert.Contains("<< /Type /ExtGState /ca 0 >>", Text(document));
    }

    [Fact]
    public void The_same_opacity_on_many_pages_is_one_object()
    {
        var document = new PdfDocument { CompressStreams = false };
        for (int i = 0; i < 3; i++)
        {
            var drawing = document.AddPage().Drawing;
            drawing.Fill(Square(), PdfColor.Black, opacity: 0.5);
            drawing.Fill(Square(), PdfColor.Black, opacity: 0.5);
        }

        string file = Text(document);

        Assert.Single(Regex.Matches(file, @"/Type /ExtGState /ca 0\.5"));
        var references = Regex.Matches(file, @"/ExtGState << /GS1 (\d+) 0 R >>").Select(m => m.Groups[1].Value).Distinct();
        Assert.Single(references);
    }

    [Fact]
    public void Different_opacities_get_different_names_on_one_page()
    {
        var document = new PdfDocument { CompressStreams = false };
        var drawing = document.AddPage().Drawing;
        drawing.Fill(Square(), PdfColor.Black, opacity: 0.5);
        drawing.Fill(Square(), PdfColor.Black, opacity: 0.2);

        string file = Text(document);

        Assert.Contains("/GS1 gs", file);
        Assert.Contains("/GS2 gs", file);
        Assert.Matches(@"/ExtGState << /GS1 \d+ 0 R /GS2 \d+ 0 R >>", file);
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(1.01)]
    [InlineData(double.NaN)]
    public void An_opacity_outside_0_to_1_is_refused(double opacity)
    {
        var document = new PdfDocument();
        var drawing = document.AddPage().Drawing;

        Assert.Equal("opacity", Assert.Throws<ArgumentOutOfRangeException>(() => drawing.Fill(Square(), PdfColor.Black, opacity)).ParamName);
        Assert.Equal("opacity", Assert.Throws<ArgumentOutOfRangeException>(() => drawing.Stroke(Square(), PdfColor.Black, opacity: opacity)).ParamName);
        Assert.Equal("strokeOpacity", Assert.Throws<ArgumentOutOfRangeException>(() => drawing.FillAndStroke(Square(), PdfColor.Black, PdfColor.Black, strokeOpacity: opacity)).ParamName);
    }

    [Fact]
    public void Saving_twice_gives_the_same_bytes_and_a_valid_file()
    {
        var document = new PdfDocument();
        document.AddPage().Drawing.Fill(Square(), PdfColor.Black, opacity: 0.5);

        byte[] first = PdfPageReader.SaveBytes(document);
        byte[] second = PdfPageReader.SaveBytes(document);

        Assert.Equal(first, second);
    }

    [Fact]
    public void Opacity_does_not_reach_later_page_content()
    {
        var document = new PdfDocument { CompressStreams = false };
        var page = document.AddPage();
        page.Drawing.Fill(Square(), PdfColor.Black, opacity: 0.5);
        page.AddText("after", 10, 10);

        string content = PdfPageReader.Save(document)[0].Content;

        int gs = content.IndexOf("/GS1 gs", StringComparison.Ordinal);
        int close = content.IndexOf("Q\n", gs, StringComparison.Ordinal);
        int text = content.IndexOf("(after) Tj", StringComparison.Ordinal);
        Assert.True(gs >= 0 && close > gs && text > close, content);
    }

    #endregion

    #region Private Methods

    private static PdfPath Square() => new PdfPath().AddRectangle(10, 10, 50, 50);

    private static string Text(PdfDocument document) => Encoding.Latin1.GetString(PdfPageReader.SaveBytes(document)).Replace("\r\n", "\n");

    #endregion

    #endregion
}
