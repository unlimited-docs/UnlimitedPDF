using System.Text.RegularExpressions;
using UnlimitedPDF;
using UnlimitedPDF.Models.Internal.Rendering;
using UnlimitedPDF.Tests.Support;

namespace UnlimitedPDF.Tests.Rendering;

/// <summary>
/// The preview draws what the drawing surface writes (AC-29, D-016): opacity, soft masks, gradients, and patterns
/// become SVG opacity, masks, gradients, and patterns, within the new bounds (A-06).
/// </summary>
public class PageRendererDrawingTests
{
    #region Methods

    #region Public Methods

    [Fact]
    public void Fill_and_stroke_opacity_are_drawn()
    {
        var svg = Svg(d =>
        {
            d.Fill(Square(), PdfColor.FromRgb(255, 0, 0), opacity: 0.5);
            d.Stroke(Square(), PdfColor.Black, new PdfStrokeStyle { Width = 2 }, opacity: 0.25);
        });

        Assert.Contains("fill=\"#ff0000\" fill-opacity=\"0.5\"", svg);
        Assert.Contains("stroke=\"#000000\" stroke-opacity=\"0.25\" stroke-width=\"2\"", svg);
    }

    [Fact]
    public void A_picture_with_opacity_is_drawn_with_it()
    {
        var svg = Svg(d => d.DrawImage(PdfImage.FromPixels(new byte[] { 0, 0, 255, 255 }, 1, 1), 10, 10, 50, 50, opacity: 0.4));

        Assert.Matches("<use href=\"#[^\"]+\" transform=\"[^\"]+\" opacity=\"0.4\"/>", svg);
    }

    [Fact]
    public void Glyphs_with_opacity_are_drawn_with_it()
    {
        var builder = new TestFontBuilder();
        builder.MapCharacters("A");
        var font = PdfFont.FromBytes(builder.Build());
        var run = new PdfGlyphRun(new[] { font.Font.CharacterMap.GlyphFor('A') }, new[] { 6.0 }, "A", new[] { 0 });

        var page = Render(d => d.DrawGlyphs(font, 10, run, 72, 700, PdfColor.FromRgb(0, 0, 255), opacity: 0.6));

        Assert.Contains("<g fill=\"#0000ff\" fill-opacity=\"0.6\">", page.Svg);
        Assert.Equal(new[] { "A" }, page.TextLines);
    }

    [Fact]
    public void A_linear_gradient_is_drawn_as_an_svg_gradient_in_the_clip()
    {
        var gradient = new PdfLinearGradient(10, 10, 110, 10, new[]
        {
            new PdfGradientStop(0, PdfColor.FromRgb(255, 0, 0)),
            new PdfGradientStop(0.5, PdfColor.FromRgb(0, 255, 0)),
            new PdfGradientStop(1, PdfColor.FromRgb(0, 0, 255)),
        });

        var svg = Svg(d => d.Fill(Square(), gradient));

        var element = Regex.Match(svg, "<linearGradient id=\"([^\"]+)\" gradientUnits=\"userSpaceOnUse\" x1=\"10\" y1=\"10\" x2=\"110\" y2=\"10\">(.*?)</linearGradient>");
        Assert.True(element.Success, svg);
        Assert.Equal(
            "<stop offset=\"0\" stop-color=\"#ff0000\"/><stop offset=\"0.5\" stop-color=\"#00ff00\"/><stop offset=\"0.5\" stop-color=\"#00ff00\"/><stop offset=\"1\" stop-color=\"#0000ff\"/>",
            element.Groups[2].Value);
        Assert.Contains($"fill=\"url(#{element.Groups[1].Value})\"", svg);
        Assert.Contains("<clipPath", svg); // the gradient paints inside the path
    }

    [Fact]
    public void A_gradient_that_does_not_extend_paints_only_between_its_ends()
    {
        var gradient = new PdfLinearGradient(0, 0, 100, 0, Stops()) { ExtendStart = false, ExtendEnd = false };

        var svg = Svg(d => d.Fill(Square(), gradient));

        // The strip starts at x = 0 and ends at x = 100.
        var region = Regex.Match(svg, "<path d=\"M(-?[\\d.]+) [^L]+L(-?[\\d.]+) [^\"]+\" transform=\"[^\"]+\" fill=\"url\\(#").Groups;
        Assert.Equal("0", region[1].Value);
        Assert.Equal("100", region[2].Value);
    }

    [Fact]
    public void A_radial_gradient_is_drawn_with_its_focal_circle()
    {
        var gradient = new PdfRadialGradient(50, 50, 5, 60, 60, 40, Stops());

        var svg = Svg(d => d.Fill(Square(), gradient));

        Assert.Matches("<radialGradient id=\"[^\"]+\" gradientUnits=\"userSpaceOnUse\" cx=\"60\" cy=\"60\" r=\"40\" fx=\"50\" fy=\"50\" fr=\"5\">", svg);
    }

    [Fact]
    public void A_radial_gradient_drawn_outward_from_a_larger_circle_is_reversed()
    {
        var gradient = new PdfRadialGradient(50, 50, 40, 50, 50, 0, Stops());

        var svg = Svg(d => d.Fill(Square(), gradient));

        Assert.Matches("<radialGradient [^>]*cx=\"50\" cy=\"50\" r=\"40\" fx=\"50\" fy=\"50\" fr=\"0\"><stop offset=\"0\" stop-color=\"#0000ff\"/><stop offset=\"1\" stop-color=\"#ff0000\"/>", svg);
    }

    [Fact]
    public void Gradient_stop_opacity_is_drawn_as_a_luminosity_mask()
    {
        var gradient = new PdfLinearGradient(0, 0, 100, 0, new[]
        {
            new PdfGradientStop(0, PdfColor.FromRgb(255, 0, 0), opacity: 1),
            new PdfGradientStop(1, PdfColor.FromRgb(255, 0, 0), opacity: 0),
        });

        var svg = Svg(d => d.Fill(Square(), gradient));

        var mask = Regex.Match(svg, "<mask id=\"([^\"]+)\" maskUnits=\"userSpaceOnUse\" x=\"0\" y=\"0\" width=\"595.28\" height=\"841.89\">(.*?)</mask>");
        Assert.True(mask.Success, svg);
        Assert.Contains("fill=\"url(#", mask.Groups[2].Value); // the gray shading of the opacities
        Assert.Matches("<stop offset=\"0\" stop-color=\"#ffffff\"/><stop offset=\"1\" stop-color=\"#000000\"/>", svg);
        Assert.Contains($"<g mask=\"url(#{mask.Groups[1].Value})\">", svg);
    }

    [Fact]
    public void A_tiling_pattern_is_drawn_once_and_tiled()
    {
        // Fills under one transformation share one definition, so many hatch fills stay small (review R-C05).
        var hatch = new PdfTilingPattern(10, 10, cell => cell.Stroke(new PdfPath().MoveTo(0, 0).LineTo(10, 10), PdfColor.Black));

        var svg = Svg(d =>
        {
            d.Fill(Square(), hatch);
            d.Fill(new PdfPath().AddRectangle(200, 200, 50, 50), hatch);
        });

        Assert.Single(Regex.Matches(svg, "<g id=\"t-t\\d+\">"));
        var patterns = Regex.Matches(svg, "<pattern id=\"([^\"]+)\" patternUnits=\"userSpaceOnUse\" x=\"0\" y=\"0\" width=\"10\" height=\"10\" patternTransform=\"[^\"]+\"><use href=\"#t-t\\d+\"/></pattern>");
        var pattern = Assert.Single(patterns);
        Assert.Equal(2, Regex.Matches(svg, $"fill=\"url\\(#{pattern.Groups[1].Value}\\)\"").Count);
    }

    [Fact]
    public void A_pattern_inside_a_form_maps_to_the_form_placement()
    {
        // The form is placed at (50, 50) and scales its fill by 2: the pattern's cells keep the form's space, so the
        // pattern transform undoes only the scale inside the form (review C-07).
        var pdf = RenderTestFiles.OnePage("/X0 Do", "<< /XObject << /X0 5 0 R >> >>", new[]
        {
            (5, "/Type /XObject /Subtype /Form /BBox [0 0 100 100] /Matrix [1 0 0 1 50 50] /Resources << /Pattern << /P0 6 0 R >> >>",
                (byte[]?)Encoding.ASCII.GetBytes("2 0 0 2 0 0 cm /Pattern cs /P0 scn 0 0 10 10 re f")),
            (6, "/PatternType 1 /PaintType 1 /TilingType 1 /BBox [0 0 4 4] /XStep 4 /YStep 4", (byte[]?)Encoding.ASCII.GetBytes("0 0 1 rg 0 0 2 2 re f")),
        });

        var page = RenderTestFiles.RenderFirst(pdf);

        Assert.True(page.IsDrawn, page.Reason);
        Assert.Contains("patternTransform=\"matrix(0.5 0 0 0.5 0 0)\"", page.Svg);
    }

    [Theory]
    [InlineData("0 0 m 10 0 l /P0 scn 10 10 l f", "scn")]
    [InlineData("0 0 m 10 0 l W /P0 scn n", "scn")]
    [InlineData("0 0 m 10 0 l W* /G0 gs n", "gs")]
    public void A_pattern_or_soft_mask_set_while_a_path_or_clip_is_pending_is_refused(string content, string op)
    {
        // A cell or mask group drawn there would take the pending path or clip as its own (review R-C04). PDF allows
        // only path operators there, and a clip without a path is refused by W itself, so neither is ever drawn.
        var pdf = RenderTestFiles.OnePage("/Pattern cs " + content, "<< /Pattern << /P0 5 0 R >> /ExtGState << /G0 << /SMask << /S /Alpha /G 6 0 R >> >> >> >>", new[]
        {
            (5, "/PatternType 1 /PaintType 1 /TilingType 1 /BBox [0 0 4 4] /XStep 4 /YStep 4", (byte[]?)Encoding.ASCII.GetBytes("0 0 2 2 re f")),
            (6, "/Type /XObject /Subtype /Form /BBox [0 0 10 10] /Group << /S /Transparency >>", (byte[]?)Encoding.ASCII.GetBytes("0 0 5 5 re f")),
        });

        var page = RenderTestFiles.RenderFirst(pdf);

        Assert.False(page.IsDrawn);
        Assert.Equal($"A path on the page is not finished before the operator {op}.", page.Reason);
    }

    [Fact]
    public void A_pattern_maps_its_cells_to_the_page_whatever_the_transformation_at_the_fill()
    {
        var hatch = new PdfTilingPattern(10, 10, cell => cell.Fill(new PdfPath().AddRectangle(0, 0, 5, 5), PdfColor.Black));

        var svg = Svg(d => d.Fill(Square(), hatch));

        // Page user space to SVG is [1 0 0 -1 0 841.89] on this A4 page; the fill has no transformation of its own, so the pattern's
        // transform is its matrix through the page and back: the identity.
        Assert.Contains("patternTransform=\"matrix(1 0 0 1 0 0)\"", svg);
    }

    [Fact]
    public void A_pattern_filled_under_a_rotation_and_scale_keeps_only_its_own_placement()
    {
        // The pattern's /Matrix is its placement times the transformation at the fill, and the path is drawn under
        // that transformation, so the SVG pattern keeps only the placement: on a top-left surface, the flip of its
        // 10-point cell (review C-07; the identity case above does not reach the inverse of the transformation).
        var hatch = new PdfTilingPattern(10, 10, cell => cell.Fill(new PdfPath().AddRectangle(0, 0, 5, 5), PdfColor.Black));
        var document = new PdfDocument();
        var drawing = document.AddPage().GetDrawing(PdfDrawingOrigin.TopLeft);
        drawing.Rotate(30, 150, 400);
        drawing.Scale(2, 3);
        drawing.Fill(Square(), hatch);

        var page = RenderTestFiles.RenderFirst(PdfPageReader.SaveBytes(document), null);

        Assert.True(page.IsDrawn, page.Reason);
        // The file holds the transformation to 6 decimals, so its inverse leaves a residue below 1e-5.
        var match = Regex.Match(page.Svg!, "patternTransform=\"matrix\\(([^)]*)\\)\"");
        Assert.True(match.Success, "the fill is a pattern");
        double[] actual = match.Groups[1].Value.Split(' ').Select(n => double.Parse(n, CultureInfo.InvariantCulture)).ToArray();
        double[] expected = { 1, 0, 0, -1, 0, 10 };
        for (int i = 0; i < 6; i++) Assert.Equal(expected[i], actual[i], 1e-5);
    }

    [Fact]
    public void A_tiled_picture_is_drawn_as_a_pattern_of_its_image()
    {
        var tiles = new PdfImagePattern(PdfImage.FromPixels(new byte[] { 255, 0, 0, 255 }, 1, 1), 24, 12);

        var svg = Svg(d => d.Fill(Square(), tiles));

        Assert.Matches("<g id=\"t-t\\d+\"><g clip-path=\"url\\(#[^\"]+\\)\"><use href=\"#t-i\\d+\"", svg);
        Assert.Contains("width=\"24\" height=\"12\"", svg);
    }

    [Fact]
    public void The_drawn_page_is_one_the_browser_allowlist_keeps_whole()
    {
        var (elements, attributes) = PageRendererSizeTests.Allowlist();
        var gradient = new PdfRadialGradient(50, 50, 0, 50, 50, 40, new[] { new PdfGradientStop(0, PdfColor.Black, 0.5), new PdfGradientStop(1, PdfColor.White) });
        var hatch = new PdfTilingPattern(10, 10, cell => cell.Fill(new PdfPath().AddRectangle(0, 0, 5, 5), PdfColor.Black, opacity: 0.5));

        var svg = Svg(d =>
        {
            d.Fill(Square(), gradient);
            d.Fill(Square(), hatch);
            d.Stroke(Square(), PdfColor.Black, opacity: 0.5);
            d.DrawImage(PdfImage.FromPixels(new byte[] { 0, 0, 0, 128 }, 1, 1), 0, 0, 10, 10, opacity: 0.5);
        });

        Assert.Empty(Regex.Matches(svg, "<([A-Za-z]+)[ />]").Select(m => m.Groups[1].Value).Except(elements));
        Assert.Empty(Regex.Matches(svg, " ([A-Za-z:-]+)=\"").Select(m => m.Groups[1].Value).Except(attributes));
    }

    [Theory]
    [InlineData("drawing-custom-page")]
    [InlineData("drawing-top-left")]
    public void The_drawing_golden_pages_are_drawn_whole(string name)
    {
        var page = RenderTestFiles.RenderFirst(GoldenDocuments.Build(name));

        Assert.True(page.IsDrawn, page.Reason);
        Assert.Contains("<pattern ", page.Svg);
        Assert.Contains("opacity=\"", page.Svg);
        if (name == "drawing-custom-page")
        {
            foreach (string element in new[] { "<linearGradient ", "<radialGradient ", "<mask ", "<clipPath " }) Assert.Contains(element, page.Svg);
        }
    }

    [Fact]
    public void Shading_colours_are_bounded()
    {
        var gradient = new PdfLinearGradient(0, 0, 100, 0, Stops(10));

        Assert.True(Render(d => d.Fill(Square(), gradient)).IsDrawn);
        var page = Render(d => d.Fill(Square(), gradient), PageRenderLimits.Default with { MaxShadingStops = 8 });

        Assert.False(page.IsDrawn);
        Assert.Contains("too many colours", page.Reason);
    }

    [Fact]
    public void A_pattern_that_uses_itself_stops_at_the_pattern_bound()
    {
        var pdf = RenderTestFiles.OnePage("/Pattern cs /P1 scn 0 0 10 10 re f", "<< /Pattern << /P1 5 0 R >> >>", new[]
        {
            (5, "/Type /Pattern /PatternType 1 /PaintType 1 /TilingType 1 /BBox [0 0 10 10] /XStep 10 /YStep 10 /Resources << /Pattern << /P1 5 0 R >> >>",
                (byte[]?)Encoding.ASCII.GetBytes("/Pattern cs /P1 scn 0 0 5 5 re f")),
        });

        var page = RenderTestFiles.RenderFirst(pdf);

        Assert.False(page.IsDrawn);
        Assert.Contains("nests patterns too deeply", page.Reason);
        Assert.Null(page.Svg);
    }

    [Fact]
    public void Nested_patterns_are_bounded()
    {
        var inner = new PdfTilingPattern(5, 5, cell => cell.Fill(new PdfPath().AddRectangle(0, 0, 2, 2), PdfColor.Black));
        var outer = new PdfTilingPattern(10, 10, cell => cell.Fill(new PdfPath().AddRectangle(0, 0, 10, 10), inner));

        Assert.True(Render(d => d.Fill(Square(), outer)).IsDrawn);
        Assert.Contains("nests patterns too deeply", Render(d => d.Fill(Square(), outer), PageRenderLimits.Default with { MaxPatternDepth = 1 }).Reason);
    }

    [Fact]
    public void A_soft_mask_that_masks_itself_stops_at_the_mask_bound()
    {
        var pdf = RenderTestFiles.OnePage("/G1 gs 0 0 10 10 re f", "<< /ExtGState << /G1 6 0 R >> >>", new[]
        {
            (5, "/Type /XObject /Subtype /Form /BBox [0 0 10 10] /Group << /S /Transparency >> /Resources << /ExtGState << /G1 6 0 R >> >>",
                (byte[]?)Encoding.ASCII.GetBytes("/G1 gs 1 g 0 0 10 10 re f")),
            (6, "<< /Type /ExtGState /SMask << /Type /Mask /S /Luminosity /G 5 0 R >> >>", null),
        });

        var page = RenderTestFiles.RenderFirst(pdf);

        Assert.False(page.IsDrawn);
        Assert.Contains("nests soft masks too deeply", page.Reason);
    }

    [Fact]
    public void Soft_masks_are_bounded()
    {
        var gradient = new PdfLinearGradient(0, 0, 100, 0, new[] { new PdfGradientStop(0, PdfColor.Black, 0), new PdfGradientStop(1, PdfColor.Black) });

        Assert.True(Render(d => d.Fill(Square(), gradient)).IsDrawn);
        Assert.Contains("nests soft masks too deeply", Render(d => d.Fill(Square(), gradient), PageRenderLimits.Default with { MaxSoftMaskDepth = 0 }).Reason);
    }

    [Fact]
    public void An_uploaded_file_too_large_to_draw_is_refused_not_drawn_in_part()
    {
        var hatch = new PdfTilingPattern(10, 10, cell => cell.Fill(new PdfPath().AddRectangle(0, 0, 5, 5), PdfColor.Black));
        var document = new PdfDocument();
        var drawing = document.AddPage().Drawing;
        for (int i = 0; i < 400; i++) drawing.Fill(new PdfPath().AddRectangle(i, i, 10, 10), hatch);
        var file = PdfFile.FromBytes(PdfPageReader.SaveBytes(document));

        Assert.True(PdfPageRenderer.Render(file, 0, "t").IsDrawn);
        var page = PdfPageRenderer.Render(file, 0, "t", PageRenderLimits.Default with { MaxOutputCharacters = 20_000 });

        Assert.False(page.IsDrawn);
        Assert.Null(page.Svg);
        Assert.Contains("too large", page.Reason);
    }

    [Theory]
    [InlineData("/G1 gs", "/G1 << /BM /Multiply >>", "blend mode")]
    [InlineData("/G1 gs", "/G1 << /Font [5 0 R 12] >>", "graphics state entry Font")]
    [InlineData("/G1 gs", "/G1 << /SMask << /S /Luminosity /G 5 0 R /TR 7 0 R >> >>", "soft mask transfer function")]
    [InlineData("/Missing gs", "/G1 << >>", "graphics state it doesn't have")]
    public void Graphics_states_it_does_not_draw_are_refused(string content, string states, string reason)
    {
        var pdf = RenderTestFiles.OnePage(content + " 0 0 1 1 re f", $"<< /ExtGState << {states} >> >>", new[]
        {
            (5, "/Type /XObject /Subtype /Form /BBox [0 0 1 1] /Group << /S /Transparency >>", (byte[]?)Encoding.ASCII.GetBytes("1 g 0 0 1 1 re f")),
        });

        Assert.Contains(reason, RenderTestFiles.RenderFirst(pdf).Reason);
    }

    [Theory]
    [InlineData("/ShadingType 4 /ColorSpace /DeviceRGB", "kind of shading")]
    [InlineData("/ShadingType 2 /ColorSpace /Lab /Coords [0 0 1 0] /Function << /FunctionType 2 /Domain [0 1] /N 1 >>", "colour space")]
    [InlineData("/ShadingType 2 /ColorSpace /DeviceGray /Coords [0 0 1 0] /Function << /FunctionType 0 /Domain [0 1] >>", "shading function")]
    [InlineData("/ShadingType 3 /ColorSpace /DeviceGray /Coords [0 0 1 5 0 1] /Function << /FunctionType 2 /Domain [0 1] /N 1 >>", "circles cross")]
    [InlineData("/ShadingType 2 /ColorSpace /DeviceGray /Coords [0 0 1 0] /BBox [0 0 1 1] /Function << /FunctionType 2 /Domain [0 1] /N 1 >>", "bounding box")]
    public void Shadings_it_does_not_draw_are_refused(string shading, string reason)
    {
        var pdf = RenderTestFiles.OnePage("/Sh1 sh", $"<< /Shading << /Sh1 << {shading} >> >> >>");

        var page = RenderTestFiles.RenderFirst(pdf);

        Assert.False(page.IsDrawn);
        Assert.Contains(reason, page.Reason);
    }

    [Fact]
    public void A_gray_exponential_shading_is_sampled_into_stops()
    {
        var pdf = RenderTestFiles.OnePage("/Sh1 sh", "<< /Shading << /Sh1 << /ShadingType 2 /ColorSpace /DeviceGray /Coords [0 0 100 0] /Function << /FunctionType 2 /Domain [0 1] /C0 [0] /C1 [1] /N 2 >> >> >> >>");

        var svg = RenderTestFiles.RenderFirst(pdf).Svg!;

        Assert.Equal(9, Regex.Matches(svg, "<stop ").Count);
        Assert.Contains("<stop offset=\"0.5\" stop-color=\"#404040\"/>", svg); // 0.5 squared is 0.25
    }

    [Fact]
    public void Uncoloured_patterns_and_text_in_patterns_are_refused()
    {
        var uncoloured = RenderTestFiles.OnePage("/Pattern cs /P1 scn 0 0 1 1 re f", "<< /Pattern << /P1 5 0 R >> >>", new[]
        {
            (5, "/PatternType 1 /PaintType 2 /TilingType 1 /BBox [0 0 1 1] /XStep 1 /YStep 1", (byte[]?)Encoding.ASCII.GetBytes("0 0 1 1 re f")),
        });
        Assert.Contains("uncoloured pattern", RenderTestFiles.RenderFirst(uncoloured).Reason);

        var text = RenderTestFiles.OnePage("/Pattern cs /P1 scn BT /F1 12 Tf (A) Tj ET",
            "<< /Pattern << /P1 5 0 R >> /Font << /F1 << /Type /Font /Subtype /Type1 /BaseFont /Helvetica >> >> >>", new[]
            {
                (5, "/PatternType 1 /PaintType 1 /TilingType 1 /BBox [0 0 1 1] /XStep 1 /YStep 1", (byte[]?)Encoding.ASCII.GetBytes("0 0 1 1 re f")),
            });
        Assert.Contains("text with a pattern", RenderTestFiles.RenderFirst(text).Reason);
    }

    [Fact]
    public void Patterns_that_multiply_inside_each_other_are_refused()
    {
        // Each cell paints the next pattern 16 times: the drawing stays small, but a viewer would draw 16^7 cells for
        // one tile (review SEC-01). Two levels of the same fan-out are drawn.
        static PdfTilingPattern Nest(int levels)
        {
            var pattern = new PdfTilingPattern(4, 4, cell => cell.Fill(new PdfPath().AddRectangle(0, 0, 1, 1), PdfColor.Black));
            for (int level = 1; level < levels; level++)
            {
                var inner = pattern;
                pattern = new PdfTilingPattern(4, 4, cell =>
                {
                    for (int i = 0; i < 16; i++) cell.Fill(new PdfPath().AddRectangle(0, 0, 4, 4), inner);
                });
            }
            return pattern;
        }

        var deep = Render(d => d.Fill(Square(), Nest(8)));
        Assert.False(deep.IsDrawn);
        Assert.Contains("repeat inside each other too often", deep.Reason);
        Assert.True(Render(d => d.Fill(Square(), Nest(2))).IsDrawn);
    }

    [Fact]
    public void A_shading_pattern_painted_twice_is_defined_once()
    {
        // Each paint used to add its own gradient of up to 1,024 stops (review SEC-03).
        var pdf = RenderTestFiles.OnePage("/Pattern cs /P1 scn 0 0 10 10 re f 20 0 10 10 re f", "<< /Pattern << /P1 5 0 R >> >>", new[]
        {
            (5, "<< /PatternType 2 /Shading << /ShadingType 2 /ColorSpace /DeviceRGB /Coords [0 0 10 0] /Function << /FunctionType 2 /Domain [0 1] /C0 [1 0 0] /C1 [0 0 1] /N 1 >> /Extend [true true] >> >>", (byte[]?)null),
        });

        var page = RenderTestFiles.RenderFirst(pdf);

        Assert.True(page.IsDrawn, page.Reason);
        Assert.Equal(1, page.Svg!.Split("<linearGradient").Length - 1);
    }

    [Fact]
    public void A_tiling_cell_whose_box_does_not_start_at_the_origin_is_moved_to_the_tile()
    {
        // An SVG pattern's content starts at the tile's corner, so a cell boxed [-5 -5 5 5] moves back by (5, 5)
        // (review C-01).
        var pdf = RenderTestFiles.OnePage("/Pattern cs /P1 scn 0 0 100 100 re f", "<< /Pattern << /P1 5 0 R >> >>", new[]
        {
            (5, "/PatternType 1 /PaintType 1 /TilingType 1 /BBox [-5 -5 5 5] /XStep 10 /YStep 10", (byte[]?)Encoding.ASCII.GetBytes("0 0 1 rg -5 -5 10 10 re f")),
        });

        var page = RenderTestFiles.RenderFirst(pdf);

        Assert.True(page.IsDrawn, page.Reason);
        Assert.Contains("x=\"-5\" y=\"-5\" width=\"10\" height=\"10\"", page.Svg);
        Assert.Contains("transform=\"translate(5 5)\"/></pattern>", page.Svg);
        Assert.DoesNotContain("translate(", Svg(d => d.Fill(Square(), new PdfTilingPattern(10, 10, cell => cell.Fill(new PdfPath().AddRectangle(0, 0, 5, 5), PdfColor.Black)))));
    }

    [Fact]
    public void A_soft_mask_set_while_another_is_in_force_is_refused()
    {
        // In PDF the second mask replaces the first; SVG masks would multiply (review C-03).
        var pdf = RenderTestFiles.OnePage("q /G1 gs /G2 gs 0 0 10 10 re f Q", "<< /ExtGState << /G1 6 0 R /G2 6 0 R >> >>", new[]
        {
            (5, "/Type /XObject /Subtype /Form /BBox [0 0 10 10] /Group << /S /Transparency >>", (byte[]?)Encoding.ASCII.GetBytes("1 g 0 0 10 10 re f")),
            (6, "<< /Type /ExtGState /SMask << /Type /Mask /S /Luminosity /G 5 0 R >> >>", null),
        });

        Assert.Contains("replaces a soft mask", RenderTestFiles.RenderFirst(pdf).Reason);
        Assert.True(RenderTestFiles.RenderFirst(RenderTestFiles.OnePage("q /G1 gs 0 0 10 10 re f Q q /G2 gs 0 0 10 10 re f Q", "<< /ExtGState << /G1 6 0 R /G2 6 0 R >> >>", new[]
        {
            (5, "/Type /XObject /Subtype /Form /BBox [0 0 10 10] /Group << /S /Transparency >>", (byte[]?)Encoding.ASCII.GetBytes("1 g 0 0 10 10 re f")),
            (6, "<< /Type /ExtGState /SMask << /Type /Mask /S /Luminosity /G 5 0 R >> >>", null),
        })).IsDrawn);
    }

    [Fact]
    public void Text_in_a_soft_mask_or_a_pattern_cell_is_not_a_line_of_the_page()
    {
        // Mask content is never seen, and a cell's text is drawn once per tile (review C-06).
        const string font = "/Font << /F1 << /Type /Font /Subtype /Type1 /BaseFont /Helvetica >> >>";
        var pdf = RenderTestFiles.OnePage("q /G1 gs /Pattern cs /P1 scn 0 0 10 10 re f Q BT /F1 12 Tf (Seen) Tj ET",
            $"<< /ExtGState << /G1 6 0 R >> /Pattern << /P1 7 0 R >> {font} >>", new[]
            {
                (5, $"/Type /XObject /Subtype /Form /BBox [0 0 10 10] /Group << /S /Transparency >> /Resources << {font} >>", (byte[]?)Encoding.ASCII.GetBytes("1 g BT /F1 12 Tf (Mask) Tj ET")),
                (6, "<< /Type /ExtGState /SMask << /Type /Mask /S /Luminosity /G 5 0 R >> >>", null),
                (7, $"/PatternType 1 /PaintType 1 /TilingType 1 /BBox [0 0 10 10] /XStep 10 /YStep 10 /Resources << {font} >>", (byte[]?)Encoding.ASCII.GetBytes("BT /F1 12 Tf (Cell) Tj ET")),
            });

        var page = RenderTestFiles.RenderFirst(pdf);

        Assert.True(page.IsDrawn, page.Reason);
        Assert.Equal(new[] { "Seen" }, page.TextLines);
    }

    [Fact]
    public void Device_colours_set_with_sc_are_drawn()
    {
        var svg = RenderTestFiles.RenderFirst(RenderTestFiles.OnePage("/DeviceRGB cs 0 0 1 sc 0 0 10 10 re f /DeviceCMYK CS 0 1 1 0 SC 0 0 10 10 re S")).Svg!;

        Assert.Contains("fill=\"#0000ff\"", svg);
        Assert.Contains("stroke=\"#ff0000\"", svg);
    }

    #endregion

    #region Private Methods

    private static PdfPath Square() => new PdfPath().AddRectangle(10, 10, 100, 100);

    private static PdfGradientStop[] Stops(int count = 2) => Enumerable.Range(0, count)
        .Select(i => new PdfGradientStop(i / (double)(count - 1), i % 2 == 0 ? PdfColor.FromRgb(255, 0, 0) : PdfColor.FromRgb(0, 0, 255)))
        .ToArray();

    private static PageRenderResult Render(Action<PdfPageDrawing> draw, PageRenderLimits? limits = null)
    {
        var document = new PdfDocument();
        draw(document.AddPage().Drawing);
        return RenderTestFiles.RenderFirst(PdfPageReader.SaveBytes(document), limits);
    }

    private static string Svg(Action<PdfPageDrawing> draw)
    {
        var page = Render(draw);
        Assert.True(page.IsDrawn, page.Reason);
        return page.Svg!;
    }

    #endregion

    #endregion
}
