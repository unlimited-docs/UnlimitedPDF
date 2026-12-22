using System.Text.RegularExpressions;
using UnlimitedPDF;
using UnlimitedPDF.Tests.Rendering;

namespace UnlimitedPDF.Tests;

/// <summary>
/// The page drawing surface core (WR-043): paths, line styles, colours, save and restore, transforms, origins, and
/// refusal of invalid values at the call.
/// </summary>
public class DrawingSurfaceTests
{
    #region Methods

    #region Public Methods

    [Fact]
    public void A_path_with_lines_curves_and_several_subpaths_is_written_exactly()
    {
        var (document, page) = Page();
        var path = new PdfPath()
            .MoveTo(10, 10).LineTo(100, 10).CurveTo(120, 10, 130, 30, 130, 50).Close()
            .MoveTo(200, 200).LineTo(250, 250);

        page.Drawing.Fill(path, new PdfColor(1, 0, 0));

        string content = Content(document);
        Assert.Contains("q\n1 0 0 rg\n10 10 m\n100 10 l\n120 10 130 30 130 50 c\nh\n200 200 m\n250 250 l\nf\nQ", content);
    }

    [Fact]
    public void A_star_fills_with_the_rule_the_caller_chooses()
    {
        var (document, page) = Page();
        var star = Star();

        page.Drawing.Fill(star, PdfColor.Black, rule: PdfFillRule.NonZero);
        page.Drawing.Fill(star, PdfColor.Black, rule: PdfFillRule.EvenOdd);

        string content = Content(document);
        Assert.Contains("\nf\nQ", content);
        Assert.Contains("\nf*\nQ", content);
    }

    [Fact]
    public void Line_styles_are_written_exactly()
    {
        var (document, page) = Page();
        var style = new PdfStrokeStyle { Width = 0.25, Dash = new[] { 6.0, 3.0 }, DashPhase = 2, Join = PdfLineJoin.Round, Cap = PdfLineCap.Square, MiterLimit = 4 };

        page.Drawing.Stroke(new PdfPath().MoveTo(0, 0).LineTo(100, 0), new PdfColor(0, 0, 1), style);

        Assert.Contains("0 0 1 RG\n0.25 w 2 J 1 j 4 M\n[6 3] 2 d\n0 0 m\n100 0 l\nS\n", Content(document));
    }

    [Fact]
    public void A_zero_length_dash_with_round_caps_draws_dots()
    {
        var (document, page) = Page();

        page.Drawing.Stroke(new PdfPath().MoveTo(0, 0).LineTo(100, 0), PdfColor.Black, new PdfStrokeStyle { Width = 3, Dash = new[] { 0.0, 6.0 }, Cap = PdfLineCap.Round });

        Assert.Contains("3 w 1 J 0 j 10 M\n[0 6] 0 d\n", Content(document));
    }

    [Fact]
    public void Fill_and_stroke_writes_both_colours_and_one_operator()
    {
        var (document, page) = Page();

        page.Drawing.FillAndStroke(Star(), new PdfColor(1, 1, 0), PdfColor.Black, rule: PdfFillRule.EvenOdd);

        string content = Content(document);
        Assert.Contains("1 1 0 rg\n0 0 0 RG\n1 w 0 J 0 j 10 M\n", content);
        Assert.Contains("\nB*\nQ", content);
    }

    [Fact]
    public void Transforms_apply_to_later_drawing_and_restore_ends_them()
    {
        var (document, page) = Page();
        var square = new PdfPath().AddRectangle(0, 0, 10, 10);
        var drawing = page.Drawing;

        drawing.Save();
        drawing.Translate(100, 200);
        drawing.Rotate(90);
        drawing.Fill(square, PdfColor.Black);
        drawing.Restore();
        drawing.Fill(square, PdfColor.Black);

        string content = Content(document);
        Assert.Contains("q\n0 1 -1 0 100 200 cm\n", content);
        Assert.EndsWith("q\n0 0 0 rg\n0 0 m\n10 0 l\n10 10 l\n0 10 l\nh\nf\nQ", content);
        Assert.Equal(0, drawing.SaveDepth);
    }

    [Fact]
    public void Rotating_around_a_centre_keeps_the_centre_in_place()
    {
        var (_, page) = Page();
        var drawing = page.Drawing;

        drawing.Rotate(30, 150, 400);

        var (x, y) = drawing.CurrentTransform.TransformPoint(150, 400);
        Assert.Equal(150, x, 9);
        Assert.Equal(400, y, 9);
    }

    [Fact]
    public void A_full_matrix_is_applied_as_given()
    {
        var (document, page) = Page();
        page.Drawing.Transform(new PdfMatrix(1, 0.5, 0.25, 1, 10, 20));

        page.Drawing.Fill(new PdfPath().AddRectangle(0, 0, 1, 1), PdfColor.Black);

        Assert.Contains("q\n1 0.5 0.25 1 10 20 cm\n", Content(document));
    }

    [Fact]
    public void The_top_left_origin_draws_the_same_place_as_the_bottom_left_origin_for_mapped_content()
    {
        var (_, page) = Page();
        var topLeft = page.GetDrawing(PdfDrawingOrigin.TopLeft);

        Assert.Equal(PdfDrawingOrigin.TopLeft, topLeft.Origin);
        Assert.Equal(new PdfMatrix(1, 0, 0, -1, 0, 841.89), topLeft.CurrentTransform);
        var (x, y) = topLeft.CurrentTransform.TransformPoint(72, 50);
        Assert.Equal(72, x, 9);
        Assert.Equal(841.89 - 50, y, 9);
    }

    [Fact]
    public void Both_origins_render_the_same_page_for_content_mapped_between_them()
    {
        // AC-25 (CR-001): a gradient, a clip, a see-through fill, and a stroke placed at y on the top-left origin and at
        // height - y on the bottom-left origin land in the same places once each element's transform is applied.
        const double height = 300;
        string Rendered(PdfDrawingOrigin origin)
        {
            Func<double, double> y = origin == PdfDrawingOrigin.TopLeft ? value => value : value => height - value;
            PdfPath Box(double left, double top, double right, double bottom) =>
                new PdfPath().MoveTo(left, y(top)).LineTo(right, y(top)).LineTo(right, y(bottom)).LineTo(left, y(bottom)).Close();
            var document = new PdfDocument();
            var drawing = document.AddPage(400, height).GetDrawing(origin);
            var stops = new[] { new PdfGradientStop(0, PdfColor.FromRgb(255, 0, 0)), new PdfGradientStop(1, PdfColor.FromRgb(0, 0, 255)) };
            drawing.Fill(Box(20, 20, 200, 80), new PdfLinearGradient(20, y(20), 20, y(80), stops));
            drawing.Save();
            drawing.Clip(Box(240, 20, 380, 140));
            drawing.Fill(Box(220, 10, 390, 150), PdfColor.FromRgb(0, 128, 0), 0.5);
            drawing.Restore();
            drawing.Stroke(new PdfPath().MoveTo(20, y(200)).LineTo(380, y(260)), PdfColor.Black, new PdfStrokeStyle { Width = 2 });

            var page = RenderTestFiles.RenderFirst(PdfPageReader.SaveBytes(document));
            Assert.True(page.IsDrawn, page.Reason);
            return PageSpace(page.Svg!);
        }

        Assert.Equal(Rendered(PdfDrawingOrigin.BottomLeft), Rendered(PdfDrawingOrigin.TopLeft));
    }

    [Fact]
    public void The_top_left_origin_uses_the_exact_page_height()
    {
        var document = new PdfDocument();
        var page = document.AddPage(360, 504);

        page.GetDrawing(PdfDrawingOrigin.TopLeft).Fill(new PdfPath().AddRectangle(72, 50, 100, 20), PdfColor.Black);

        Assert.Contains("q\n1 0 0 -1 0 504 cm\n0 0 0 rg\n72 50 m\n", Content(document));
    }

    [Fact]
    public void The_bottom_left_surface_is_the_same_object_on_every_read()
    {
        var (_, page) = Page();

        Assert.Same(page.Drawing, page.Drawing);
        Assert.NotSame(page.GetDrawing(PdfDrawingOrigin.BottomLeft), page.GetDrawing(PdfDrawingOrigin.BottomLeft));
    }

    [Fact]
    public void Drawing_is_written_in_call_order_with_the_page_content_and_never_transforms_it()
    {
        var (document, page) = Page();
        page.AddText("first", 10, 10);
        page.Drawing.Rotate(45);
        page.Drawing.Fill(new PdfPath().AddRectangle(0, 0, 5, 5), PdfColor.Black);
        page.AddRectangle(20, 20, 5, 5, new PdfColor(0, 1, 0));

        string content = Content(document);
        int text = content.IndexOf("(first) Tj", StringComparison.Ordinal);
        int drawn = content.IndexOf("cm\n0 0 0 rg", StringComparison.Ordinal);
        int rectangle = content.IndexOf("0 1 0 rg 20 20 5 5 re f", StringComparison.Ordinal);
        Assert.True(text >= 0 && drawn > text && rectangle > drawn, content);
        Assert.Equal(content.Split("\nq\n").Length - 1, content.Split("\nQ\n").Length - 1 + (content.EndsWith("Q", StringComparison.Ordinal) ? 0 : 0));
    }

    [Fact]
    public void Saves_nest_at_most_28_deep()
    {
        var (_, page) = Page();
        var drawing = page.Drawing;
        for (int i = 0; i < 28; i++) drawing.Save();

        Assert.Throws<InvalidOperationException>(() => drawing.Save());
        Assert.Equal(28, drawing.SaveDepth);
    }

    [Fact]
    public void Restore_without_a_save_is_refused()
    {
        var (_, page) = Page();

        Assert.Throws<InvalidOperationException>(() => page.Drawing.Restore());
    }

    [Fact]
    public void Saves_left_open_at_the_end_of_the_page_still_give_a_valid_file()
    {
        var (document, page) = Page();
        var drawing = page.Drawing;
        drawing.Save();
        drawing.Save();
        drawing.Scale(2, 2);
        drawing.Fill(new PdfPath().AddRectangle(0, 0, 5, 5), PdfColor.Black);

        string content = Content(document);
        Assert.Equal(Count(content, "q\n"), Count(content, "Q\n") + (content.EndsWith("Q", StringComparison.Ordinal) ? 1 : 0));
    }

    [Theory]
    [MemberData(nameof(InvalidCalls))]
    public void Invalid_values_are_refused_at_the_call_and_draw_nothing(Action<PdfPageDrawing> call, Type exception, string? paramName)
    {
        var (document, page) = Page();
        page.AddText("before", 10, 10);

        var error = Assert.Throws(exception, () => call(page.Drawing));

        if (paramName is not null) Assert.Equal(paramName, ((ArgumentException)error).ParamName);
        Assert.DoesNotContain("q\n", Content(document));
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(-1)]
    [InlineData(double.PositiveInfinity)]
    public void Invalid_stroke_values_are_refused_when_set(double value)
    {
        var style = new PdfStrokeStyle();

        Assert.Throws<ArgumentOutOfRangeException>(() => style.Width = value);
        Assert.Throws<ArgumentOutOfRangeException>(() => style.DashPhase = value);
        Assert.Throws<ArgumentOutOfRangeException>(() => style.MiterLimit = value);
        Assert.Throws<ArgumentOutOfRangeException>(() => style.Dash = new[] { 1, value });
        if (value < 0) Assert.Equal(-1, new PdfPath().MoveTo(value, 0).Snapshot()[0].Points[0]);
        else Assert.Throws<ArgumentOutOfRangeException>(() => new PdfPath().MoveTo(value, 0));
    }

    [Fact]
    public void A_dash_pattern_cannot_be_changed_through_the_list_the_style_returns()
    {
        var style = new PdfStrokeStyle { Dash = new[] { 6.0, 3.0 } };

        Assert.IsNotType<double[]>(style.Dash);
        Assert.Throws<NotSupportedException>(() => ((IList<double>)style.Dash!)[0] = -1);
        Assert.Equal(new[] { 6.0, 3.0 }, style.Dash);
    }

    [Fact]
    public void Empty_and_all_zero_dash_patterns_are_refused()
    {
        var style = new PdfStrokeStyle();

        Assert.Throws<ArgumentException>(() => style.Dash = Array.Empty<double>());
        Assert.Throws<ArgumentException>(() => style.Dash = new[] { 0.0, 0.0 });
    }

    [Fact]
    public void A_path_must_start_with_move_to()
    {
        Assert.Throws<InvalidOperationException>(() => new PdfPath().LineTo(1, 1));
        Assert.Throws<InvalidOperationException>(() => new PdfPath().Close());
    }

    [Fact]
    public void Changing_a_path_or_style_after_a_call_does_not_change_what_it_drew()
    {
        var (document, page) = Page();
        var path = new PdfPath().MoveTo(0, 0).LineTo(10, 0);
        var style = new PdfStrokeStyle { Width = 2 };
        page.Drawing.Stroke(path, PdfColor.Black, style);

        path.LineTo(99, 99);
        style.Width = 9;

        string content = Content(document);
        Assert.Contains("2 w ", content);
        Assert.DoesNotContain("99 99", content);
    }

    [Fact]
    public void Output_does_not_depend_on_the_culture()
    {
        static byte[] Build()
        {
            var document = new PdfDocument { CompressStreams = false };
            var drawing = document.AddPage().Drawing;
            drawing.Rotate(12.5, 100.25, 200.75);
            drawing.Stroke(new PdfPath().MoveTo(0.5, 0.5).CurveTo(1.25, 2.5, 3.75, 4.5, 5.5, 6.5), new PdfColor(0.25, 0.5, 0.75), new PdfStrokeStyle { Width = 0.75, Dash = new[] { 1.5, 2.5 } });
            return PdfPageReader.SaveBytes(document);
        }

        byte[] invariant = Build();
        using (new CultureScope("tr-TR")) Assert.Equal(invariant, Build());
        using (new CultureScope("de-DE")) Assert.Equal(invariant, Build());
    }

    [Fact]
    public void Quarter_turns_write_exact_numbers()
    {
        Assert.Equal(new PdfMatrix(0, 1, -1, 0, 0, 0), PdfMatrix.CreateRotation(90));
        Assert.Equal(new PdfMatrix(-1, 0, 0, -1, 0, 0), PdfMatrix.CreateRotation(-180));
    }

    [Fact]
    public void Huge_angles_rotate_by_their_remainder_on_every_target_framework()
    {
        // 1e18 is 280 degrees past a whole number of turns; past about 8e17 degrees / 90 is a whole number, and past
        // about 8e20 it no longer fits a long, whose conversion differs between frameworks (L2-14).
        Assert.Equal(PdfMatrix.CreateRotation(280), PdfMatrix.CreateRotation(1e18));
        Assert.Equal(PdfMatrix.CreateRotation(1e300 % 360), PdfMatrix.CreateRotation(1e300));
        Assert.Equal(new PdfMatrix(0, -1, 1, 0, 0, 0), PdfMatrix.CreateRotation(270 + 360 * 1e6));
    }

    #endregion

    #region Internal Methods

    public static IEnumerable<object?[]> InvalidCalls()
    {
        var square = new PdfPath().AddRectangle(0, 0, 1, 1);
        yield return Call(d => d.Fill(null!, PdfColor.Black), typeof(ArgumentNullException), "path");
        yield return Call(d => d.Fill(new PdfPath(), PdfColor.Black), typeof(ArgumentException), "path");
        yield return Call(d => d.Fill(square, (PdfColor)null!), typeof(ArgumentNullException), "color");
        yield return Call(d => d.Fill(square, new PdfColor(1.5, 0, 0)), typeof(ArgumentOutOfRangeException), "color");
        yield return Call(d => d.Fill(square, new PdfColor(double.NaN, 0, 0)), typeof(ArgumentOutOfRangeException), "color");
        yield return Call(d => d.Fill(square, PdfColor.Black, rule: (PdfFillRule)7), typeof(ArgumentOutOfRangeException), "rule");
        yield return Call(d => d.Stroke(square, new PdfColor(0, -0.1, 0)), typeof(ArgumentOutOfRangeException), "color");
        yield return Call(d => d.FillAndStroke(square, PdfColor.Black, new PdfColor(0, 0, 2)), typeof(ArgumentOutOfRangeException), "strokeColor");
        yield return Call(d => d.Clip(new PdfPath()), typeof(ArgumentException), "path");
        yield return Call(d => d.Translate(double.NaN, 0), typeof(ArgumentOutOfRangeException), "x");
        yield return Call(d => d.Scale(1, double.NegativeInfinity), typeof(ArgumentOutOfRangeException), "scaleY");
        yield return Call(d => d.Rotate(double.NaN), typeof(ArgumentOutOfRangeException), "degrees");
    }

    #endregion

    #region Private Methods

    private static object?[] Call(Action<PdfPageDrawing> call, Type exception, string? paramName) => new object?[] { call, exception, paramName };

    private static string Content(PdfDocument document)
    {
        document.CompressStreams = false;
        return PdfPageReader.Save(document)[0].Content;
    }

    private static int Count(string text, string value)
    {
        int count = 0;
        for (int i = text.IndexOf(value, StringComparison.Ordinal); i >= 0; i = text.IndexOf(value, i + value.Length, StringComparison.Ordinal)) count++;
        return count;
    }

    private static (PdfDocument Document, PdfPage Page) Page()
    {
        var document = new PdfDocument();
        return (document, document.AddPage());
    }

    // The rendered page with every path's points and every gradient's ends in page space, rounded, so two renderings
    // that place the same shapes through different transforms compare equal. A path's points are sorted, since the two
    // may trace a shape from different corners.
    private static string PageSpace(string svg)
    {
        var lines = new List<string>();
        var gradientTransforms = new Dictionary<string, double[]>();
        foreach (Match path in Regex.Matches(svg, "<path d=\"([^\"]*)\" transform=\"matrix\\(([^)]*)\\)\"([^>]*)/>"))
        {
            var matrix = Numbers(path.Groups[2].Value);
            lines.Add(string.Join(" ", Points(Numbers(path.Groups[1].Value), matrix).Order(StringComparer.Ordinal)) + path.Groups[3].Value);
            var gradient = Regex.Match(path.Groups[3].Value, "fill=\"url\\(#([^)]+)\\)\"");
            if (gradient.Success) gradientTransforms[gradient.Groups[1].Value] = matrix;
        }
        foreach (Match gradient in Regex.Matches(svg, "<linearGradient id=\"([^\"]+)\" gradientUnits=\"userSpaceOnUse\" x1=\"([^\"]+)\" y1=\"([^\"]+)\" x2=\"([^\"]+)\" y2=\"([^\"]+)\""))
        {
            var ends = Numbers(string.Join(" ", gradient.Groups[2].Value, gradient.Groups[3].Value, gradient.Groups[4].Value, gradient.Groups[5].Value));
            lines.Add("gradient " + string.Join(" ", Points(ends, gradientTransforms[gradient.Groups[1].Value])));
        }
        Assert.NotEmpty(gradientTransforms);
        return string.Join("\n", lines);

        static double[] Numbers(string text) =>
            Regex.Matches(text, @"-?\d+(?:\.\d+)?(?:[eE][-+]?\d+)?").Select(m => double.Parse(m.Value, CultureInfo.InvariantCulture)).ToArray();

        static IEnumerable<string> Points(double[] numbers, double[] m)
        {
            for (int i = 0; i + 1 < numbers.Length; i += 2)
            {
                double x = m[0] * numbers[i] + m[2] * numbers[i + 1] + m[4], y = m[1] * numbers[i] + m[3] * numbers[i + 1] + m[5];
                yield return string.Create(CultureInfo.InvariantCulture, $"{Math.Round(x, 3) + 0.0:0.###},{Math.Round(y, 3) + 0.0:0.###}");
            }
        }
    }

    private static PdfPath Star()
    {
        var path = new PdfPath();
        for (int i = 0; i < 5; i++)
        {
            double angle = Math.PI / 2 + i * 4 * Math.PI / 5;
            double x = 300 + 100 * Math.Cos(angle), y = 400 + 100 * Math.Sin(angle);
            if (i == 0) path.MoveTo(x, y);
            else path.LineTo(x, y);
        }
        return path.Close();
    }

    #endregion

    #endregion
}
