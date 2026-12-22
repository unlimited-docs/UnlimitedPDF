using System.Text.RegularExpressions;
using UnlimitedPDF;

namespace UnlimitedPDF.Tests;

/// <summary>
/// Linear and radial gradients on the drawing surface (AC-07): shadings, stitched functions, extend flags, and soft
/// masks for transparent stops.
/// </summary>
public class DrawingGradientTests
{
    #region Methods

    #region Public Methods

    [Fact]
    public void The_stops_cannot_be_changed_through_the_list_the_gradient_returns()
    {
        var gradient = new PdfLinearGradient(0, 0, 100, 0, new[] { new PdfGradientStop(0, PdfColor.White), new PdfGradientStop(1, PdfColor.Black) });

        Assert.IsNotType<PdfGradientStop[]>(gradient.Stops);
        Assert.Throws<NotSupportedException>(() => ((IList<PdfGradientStop>)gradient.Stops)[0] = null!);
        Assert.NotNull(gradient.Stops[0]);
    }

    [Fact]
    public void Two_stops_write_an_axial_shading_with_one_function()
    {
        var gradient = new PdfLinearGradient(0, 0, 100, 0, new[] { new PdfGradientStop(0, new PdfColor(1, 0, 0)), new PdfGradientStop(1, new PdfColor(0, 0, 1)) });

        var (file, content) = Draw(d => d.Fill(Square(), gradient));

        Assert.Contains("<< /ShadingType 2 /ColorSpace /DeviceRGB /Coords [0 0 100 0] /Function << /FunctionType 2 /Domain [0 1] /C0 [1 0 0] /C1 [0 0 1] /N 1 >> /Extend [true true] >>", file);
        Assert.Contains("h\nW n\n/Sh1 sh\n", content);
        Assert.Matches(@"/Shading << /Sh1 \d+ 0 R >>", file);
    }

    [Fact]
    public void Ten_stops_write_a_stitching_function_with_nine_spans()
    {
        var stops = Enumerable.Range(0, 10).Select(i => new PdfGradientStop(i / 9.0, new PdfColor(i / 9.0, 0, 1 - i / 9.0)));
        var gradient = new PdfLinearGradient(0, 0, 0, 100, stops);

        var (file, _) = Draw(d => d.Fill(Square(), gradient));

        Assert.Contains("/FunctionType 3 /Domain [0 1]", file);
        Assert.Equal(9, Regex.Matches(file, "/FunctionType 2").Count);
        Assert.Matches(@"/Bounds \[0\.111111 0\.222222 0\.333333 0\.444444 0\.555556 0\.666667 0\.777778 0\.888889\]", file);
        Assert.Contains("/Encode [0 1 0 1 0 1 0 1 0 1 0 1 0 1 0 1 0 1]", file);
    }

    [Fact]
    public void Stops_inside_0_to_1_are_padded_with_their_end_colours()
    {
        var gradient = new PdfLinearGradient(0, 0, 100, 0, new[] { new PdfGradientStop(0.25, new PdfColor(1, 0, 0)), new PdfGradientStop(0.75, new PdfColor(0, 1, 0)) });

        var (file, _) = Draw(d => d.Fill(Square(), gradient));

        Assert.Contains("/Functions [<< /FunctionType 2 /Domain [0 1] /C0 [1 0 0] /C1 [1 0 0] /N 1 >> << /FunctionType 2 /Domain [0 1] /C0 [1 0 0] /C1 [0 1 0] /N 1 >> << /FunctionType 2 /Domain [0 1] /C0 [0 1 0] /C1 [0 1 0] /N 1 >>] /Bounds [0.25 0.75]", file);
    }

    [Fact]
    public void Two_stops_at_one_offset_make_a_hard_edge()
    {
        var stops = new[]
        {
            new PdfGradientStop(0, PdfColor.Black), new PdfGradientStop(0.5, PdfColor.Black),
            new PdfGradientStop(0.5, PdfColor.White), new PdfGradientStop(1, PdfColor.White)
        };

        var (file, _) = Draw(d => d.Fill(Square(), new PdfLinearGradient(0, 0, 100, 0, stops)));

        Assert.Contains("/Bounds [0.5]", file);
        Assert.Equal(2, Regex.Matches(file, "/FunctionType 2").Count);
    }

    [Fact]
    public void A_radial_gradient_writes_a_radial_shading()
    {
        var gradient = new PdfRadialGradient(50, 50, 0, 50, 50, 40, new[] { new PdfGradientStop(0, PdfColor.White), new PdfGradientStop(1, PdfColor.Black) });

        var (file, _) = Draw(d => d.Fill(new PdfPath().AddEllipse(10, 10, 80, 80), gradient));

        Assert.Contains("<< /ShadingType 3 /ColorSpace /DeviceRGB /Coords [50 50 0 50 50 40]", file);
    }

    [Theory]
    [InlineData(true, false, "[true false]")]
    [InlineData(false, true, "[false true]")]
    [InlineData(false, false, "[false false]")]
    public void Extend_flags_are_written(bool start, bool end, string expected)
    {
        var gradient = new PdfLinearGradient(0, 0, 100, 0, Stops()) { ExtendStart = start, ExtendEnd = end };

        var (file, _) = Draw(d => d.Fill(Square(), gradient));

        Assert.Contains("/Extend " + expected + " >>", file);
    }

    [Fact]
    public void Red_to_transparent_writes_a_soft_mask_and_no_black()
    {
        var red = new PdfColor(1, 0, 0);
        var gradient = new PdfLinearGradient(0, 0, 100, 0, new[] { new PdfGradientStop(0, red), new PdfGradientStop(1, red, opacity: 0) });

        var (file, content) = Draw(d => d.Fill(Square(), gradient));

        Assert.Contains("/C0 [1 0 0] /C1 [1 0 0]", file);
        Assert.DoesNotContain("/C1 [0 0 0]", file);
        Assert.Contains("<< /ShadingType 2 /ColorSpace /DeviceGray /Coords [0 0 100 0] /Function << /FunctionType 2 /Domain [0 1] /C0 [1] /C1 [0] /N 1 >>", file);
        Assert.Matches(@"<< /Type /ExtGState /SMask << /Type /Mask /S /Luminosity /G \d+ 0 R >> >>", file);
        Assert.Matches(@"/Subtype /Form /BBox \[10 10 60 60\] /Group << /S /Transparency /CS /DeviceGray >>", file);
        Assert.StartsWith("q\n/GS1 gs\n", content);
    }

    [Fact]
    public void Opaque_stops_write_no_soft_mask()
    {
        var (file, _) = Draw(d => d.Fill(Square(), new PdfLinearGradient(0, 0, 100, 0, Stops())));

        Assert.DoesNotContain("/SMask", file);
        Assert.DoesNotContain("ExtGState", file);
    }

    [Fact]
    public void The_soft_mask_stream_follows_stream_compression()
    {
        var gradient = new PdfLinearGradient(0, 0, 100, 0, new[] { new PdfGradientStop(0, PdfColor.Black), new PdfGradientStop(1, PdfColor.Black, 0.5) });
        var document = new PdfDocument();
        document.AddPage().Drawing.Fill(Square(), gradient);

        document.CompressStreams = true;
        string compressed = Encoding.Latin1.GetString(PdfPageReader.SaveBytes(document));
        document.CompressStreams = false;
        string plain = Encoding.Latin1.GetString(PdfPageReader.SaveBytes(document));

        Assert.Matches(@"/Subtype /Form [^\n]*/Filter /FlateDecode >>", compressed);
        Assert.Matches(@"/Subtype /Form [^\n]*/Length 8 >>", plain);
    }

    [Fact]
    public void A_rotated_gradient_stays_in_the_transform()
    {
        var (_, content) = Draw(d =>
        {
            d.Rotate(30, 50, 50);
            d.Fill(Square(), new PdfLinearGradient(0, 0, 100, 0, Stops()));
        });

        Assert.Matches(@"^q\n0\.866025 0\.5 -0\.5 0\.866025 [\d.-]+ [\d.-]+ cm\n10 10 m\n", content);
        Assert.Contains("W n\n/Sh1 sh\n", content);
    }

    [Fact]
    public void The_same_gradient_on_two_pages_is_one_shading()
    {
        var gradient = new PdfLinearGradient(0, 0, 100, 0, Stops());
        var document = new PdfDocument { CompressStreams = false };
        document.AddPage().Drawing.Fill(Square(), gradient);
        document.AddPage().Drawing.Fill(Square(), gradient);

        string file = Encoding.Latin1.GetString(PdfPageReader.SaveBytes(document));

        Assert.Single(Regex.Matches(file, "/ShadingType 2"));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(11)]
    public void Too_few_or_too_many_stops_are_refused(int count)
    {
        var stops = Enumerable.Range(0, count).Select(i => new PdfGradientStop(count == 1 ? 0 : i / (count - 1.0), PdfColor.Black)).ToArray();

        Assert.Equal("stops", Assert.Throws<ArgumentException>(() => new PdfLinearGradient(0, 0, 1, 0, stops)).ParamName);
        Assert.Equal("stops", Assert.Throws<ArgumentException>(() => new PdfRadialGradient(0, 0, 0, 0, 0, 1, stops)).ParamName);
    }

    [Fact]
    public void Descending_offsets_are_refused()
    {
        var stops = new[] { new PdfGradientStop(0.6, PdfColor.Black), new PdfGradientStop(0.4, PdfColor.White) };

        Assert.Equal("stops", Assert.Throws<ArgumentException>(() => new PdfLinearGradient(0, 0, 1, 0, stops)).ParamName);
    }

    [Fact]
    public void Invalid_gradient_values_are_refused()
    {
        Assert.Throws<ArgumentNullException>(() => new PdfLinearGradient(0, 0, 1, 0, null!));
        Assert.Throws<ArgumentException>(() => new PdfLinearGradient(0, 0, 1, 0, new[] { new PdfGradientStop(0, PdfColor.Black), null! }));
        Assert.Throws<ArgumentException>(() => new PdfLinearGradient(5, 5, 5, 5, Stops()));
        Assert.Equal("startX", Assert.Throws<ArgumentOutOfRangeException>(() => new PdfLinearGradient(double.NaN, 0, 1, 0, Stops())).ParamName);
        Assert.Equal("startRadius", Assert.Throws<ArgumentOutOfRangeException>(() => new PdfRadialGradient(0, 0, -1, 0, 0, 1, Stops())).ParamName);
        Assert.Throws<ArgumentException>(() => new PdfRadialGradient(0, 0, 0, 0, 0, 0, Stops()));
        Assert.Equal("offset", Assert.Throws<ArgumentOutOfRangeException>(() => new PdfGradientStop(1.1, PdfColor.Black)).ParamName);
        Assert.Equal("color", Assert.Throws<ArgumentOutOfRangeException>(() => new PdfGradientStop(0, new PdfColor(2, 0, 0))).ParamName);
        Assert.Equal("opacity", Assert.Throws<ArgumentOutOfRangeException>(() => new PdfGradientStop(0, PdfColor.Black, -0.5)).ParamName);
        var document = new PdfDocument();
        Assert.Equal("gradient", Assert.Throws<ArgumentNullException>(() => document.AddPage().Drawing.Fill(Square(), (PdfGradient)null!)).ParamName);
    }

    #endregion

    #region Private Methods

    private static (string File, string Content) Draw(Action<PdfPageDrawing> draw)
    {
        var document = new PdfDocument { CompressStreams = false };
        draw(document.AddPage().Drawing);
        byte[] bytes = PdfPageReader.SaveBytes(document);
        return (Encoding.Latin1.GetString(bytes).Replace("\r\n", "\n"), PdfPageReader.Read(bytes)[0].Content);
    }

    private static PdfPath Square() => new PdfPath().AddRectangle(10, 10, 50, 50);

    private static PdfGradientStop[] Stops() => new[] { new PdfGradientStop(0, PdfColor.Black), new PdfGradientStop(1, PdfColor.White) };

    #endregion

    #endregion
}
