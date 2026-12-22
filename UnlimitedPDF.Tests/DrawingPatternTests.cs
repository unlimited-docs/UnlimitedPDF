using System.Text.RegularExpressions;
using UnlimitedPDF;
using UnlimitedPDF.Models.Internal.Rendering;

namespace UnlimitedPDF.Tests;

/// <summary>
/// Tiling patterns and tiled pictures on the drawing surface (AC-08).
/// </summary>
public class DrawingPatternTests
{
    #region Methods

    #region Public Methods

    [Fact]
    public void A_diagonal_hatch_cell_is_written_as_a_tiling_pattern()
    {
        var hatch = new PdfTilingPattern(10, 10, cell => cell.Stroke(new PdfPath().MoveTo(0, 0).LineTo(10, 10), PdfColor.Black, new PdfStrokeStyle { Width = 1 }));

        var (file, content) = Draw(d => d.Fill(Square(), hatch));

        Assert.Contains("q\n/Pattern cs /P1 scn\n10 10 m\n", content);
        Assert.Contains("h\nf\nQ", content);
        Assert.Matches(@"<< /Type /Pattern /PatternType 1 /PaintType 1 /TilingType 1 /BBox \[0 0 10 10\] /XStep 10 /YStep 10 /Matrix \[1 0 0 1 0 0\] /Resources << >> /Length \d+ >>", file);
        Assert.Contains("stream\nq\n0 0 0 RG\n1 w 0 J 0 j 10 M\n0 0 m\n10 10 l\nS\nQ\n", file);
        Assert.Matches(@"/Pattern << /P1 \d+ 0 R >>", file);
    }

    [Fact]
    public void A_tiled_picture_has_its_size_and_offset()
    {
        var image = PdfImage.FromPixels(new byte[] { 255, 0, 0, 255 }, 1, 1);
        var tiles = new PdfImagePattern(image, 24, 12, offsetX: 5, offsetY: 7);

        var (file, _) = Draw(d => d.Fill(Square(), tiles));

        Assert.Matches(@"/BBox \[0 0 24 12\] /XStep 24 /YStep 12 /Matrix \[1 0 0 1 5 7\] /Resources << /XObject << /Im1 \d+ 0 R >> >>", file);
        Assert.Contains("stream\nq\n24 0 0 12 0 0 cm\n/Im1 Do\nQ\n", file);
        Assert.Equal(24, tiles.Width);
        Assert.Same(image, tiles.Image);
    }

    [Fact]
    public void A_pattern_under_rotation_takes_the_transform_in_its_matrix()
    {
        var hatch = Hatch();

        var (file, _) = Draw(d =>
        {
            d.Rotate(90);
            d.Fill(Square(), hatch);
        });

        Assert.Contains("/Matrix [0 1 -1 0 0 0]", file);
    }

    [Fact]
    public void A_top_left_pattern_puts_the_cell_top_left_at_the_origin_and_upright()
    {
        var document = new PdfDocument { CompressStreams = false };
        document.AddPage(200, 300).GetDrawing(PdfDrawingOrigin.TopLeft).Fill(Square(), new PdfTilingPattern(10, 20, cell => cell.Fill(new PdfPath().AddRectangle(0, 0, 5, 5), PdfColor.Black)));

        string file = Encoding.Latin1.GetString(PdfPageReader.SaveBytes(document));

        // Cell flip [1 0 0 -1 0 20], then the page flip [1 0 0 -1 0 300]: upright, cell top at y = 300.
        Assert.Contains("/Matrix [1 0 0 1 0 280]", file);
    }

    [Fact]
    public void A_pattern_used_inside_its_own_cell_is_refused()
    {
        PdfTilingPattern? pattern = null;
        pattern = new PdfTilingPattern(10, 10, cell => cell.Fill(Square(), pattern!));
        var document = new PdfDocument();

        Assert.Throws<InvalidOperationException>(() => document.AddPage().Drawing.Fill(Square(), pattern));
    }

    [Fact]
    public void A_cell_refuses_glyph_runs_and_writes_no_text()
    {
        var builder = new TestFontBuilder();
        builder.MapCharacters("a");
        var font = PdfFont.FromBytes(builder.Build());
        var run = new PdfGlyphRun(new[] { font.Font.CharacterMap.GlyphFor('a') }, new[] { 6.0 }, "a", new[] { 0 });
        InvalidOperationException? refused = null;

        // The cell draws the rest; only the glyph run is refused (AC-08, D-026).
        var (file, _) = Draw(d => d.Fill(Square(), new PdfTilingPattern(10, 10, cell =>
        {
            cell.Fill(new PdfPath().AddRectangle(0, 0, 5, 5), PdfColor.Black);
            refused = Assert.Throws<InvalidOperationException>(() => cell.DrawGlyphs(font, 10, run, 1, 1, PdfColor.Black));
        })));

        Assert.Equal("Glyph runs cannot be drawn in a pattern's cell.", refused!.Message);
        Assert.Contains("0 0 m\n5 0 l\n5 5 l\n0 5 l\nh\nf", file, StringComparison.Ordinal);
        Assert.DoesNotContain("BT", file, StringComparison.Ordinal);
        Assert.DoesNotContain("/FontFile", file, StringComparison.Ordinal);
    }

    [Fact]
    public void A_cell_surface_used_after_its_callback_is_refused()
    {
        PdfPageDrawing? kept = null;
        var pattern = new PdfTilingPattern(10, 10, cell =>
        {
            kept = cell;
            cell.Fill(new PdfPath().AddRectangle(0, 0, 5, 5), PdfColor.Black);
        });
        var document = new PdfDocument();
        document.AddPage().Drawing.Fill(Square(), pattern);
        byte[] before = PdfPageReader.SaveBytes(document);

        // Drawing on a kept cell surface used to be dropped without a word (L4-10, A10).
        var refused = Assert.Throws<InvalidOperationException>(() => kept!.Fill(new PdfPath().AddRectangle(0, 0, 9, 9), PdfColor.FromRgb(255, 0, 0)));

        Assert.Equal("A pattern cell's surface can be used only inside its drawCell callback.", refused.Message);
        Assert.Equal(before, PdfPageReader.SaveBytes(document));
    }

    [Fact]
    public void Patterns_used_inside_each_other_are_refused()
    {
        PdfTilingPattern? second = null;
        var first = new PdfTilingPattern(10, 10, cell => cell.Fill(Square(), second!));
        second = new PdfTilingPattern(10, 10, cell => cell.Fill(Square(), first));
        var document = new PdfDocument();

        Assert.Throws<InvalidOperationException>(() => document.AddPage().Drawing.Fill(Square(), first));
    }

    [Fact]
    public void Patterns_nest_eight_deep_and_the_document_previews()
    {
        var document = new PdfDocument();
        document.AddPage().Drawing.Fill(Square(), Nested(8));
        var file = PdfFile.FromBytes(PdfPageReader.SaveBytes(document));

        Assert.True(PdfPageRenderer.Render(file, 0, "t").IsDrawn);
    }

    [Fact]
    public void Patterns_that_fan_out_at_every_level_keep_a_small_key_and_save()
    {
        // Each cell fills the pattern below it at several placements, each a resource of its own. A key that held its
        // inner keys whole grew with the breadth to the power of the depth: ten placements eight deep needed more than
        // the largest string .NET holds, from 80 calls (review L4-01, A06).
        Assert.True(Fanned(8, 4).Cell().Key.Length <= 64, "A cell's key does not grow with what it holds.");

        var document = new PdfDocument();
        document.AddPage().Drawing.Fill(Square(), Fanned(8, 10));
        string pdf = Encoding.Latin1.GetString(PdfPageReader.SaveBytes(document));

        // One pattern on the page and ten placements at each of the seven levels below it.
        Assert.Equal(71, pdf.Split("/PatternType 1").Length - 1);
    }

    [Fact]
    public void A_pattern_first_used_on_two_threads_at_once_draws_on_both()
    {
        // Both threads are inside the cell at the same moment; neither is told the pattern is inside its own cell,
        // and both see its depth (review L2-02).
        using var both = new Barrier(2);
        var shared = new PdfTilingPattern(4, 4, cell =>
        {
            Assert.True(both.SignalAndWait(TimeSpan.FromSeconds(10)), "The other thread did not reach the cell.");
            cell.Fill(new PdfPath().AddRectangle(0, 0, 2, 2), PdfColor.Black);
        });
        var outer = new PdfTilingPattern(8, 8, cell => cell.Fill(new PdfPath().AddRectangle(0, 0, 4, 4), shared));

        byte[] Draw()
        {
            var document = new PdfDocument();
            document.AddPage().Drawing.Fill(Square(), shared);
            return PdfPageReader.SaveBytes(document);
        }
        var saves = new[] { Task.Run(Draw), Task.Run(Draw) };
        Task.WaitAll(saves, TimeSpan.FromSeconds(30));

        Assert.All(saves, save => Assert.Empty(PdfStructureChecker.Check(save.Result)));
        Assert.Equal(1, shared.Depth);
        Assert.Equal(2, outer.Cell() is not null ? outer.Depth : 0);
    }

    [Fact]
    public void A_cell_that_fills_with_its_own_pattern_on_another_thread_is_refused()
    {
        // The chain of cells being drawn follows the call into the task, so the self-use is caught there too rather
        // than starting a new thread at every level (review fix check of L2-02).
        // Each level runs on a new thread; without the check the levels would go on, so they stop after 20.
        int levels = 0;
        PdfTilingPattern? self = null;
        self = new PdfTilingPattern(4, 4, cell =>
        {
            if (Interlocked.Increment(ref levels) > 20) return;
            System.Runtime.ExceptionServices.ExceptionDispatchInfo? failure = null;
            var other = new Thread(() =>
            {
                try
                {
                    cell.Fill(new PdfPath().AddRectangle(0, 0, 2, 2), self!);
                }
                catch (Exception exception)
                {
                    failure = System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(exception);
                }
            });
            other.Start();
            other.Join();
            failure?.Throw();
        });

        var drawing = new PdfDocument().AddPage().Drawing;
        Assert.Contains("inside its own cell", Assert.Throws<InvalidOperationException>(() => drawing.Fill(Square(), self)).Message);
        Assert.Equal(1, levels);
    }

    [Theory]
    [InlineData(9)]
    [InlineData(1000)]
    public void Patterns_nested_more_than_eight_deep_are_refused_at_the_call(int depth)
    {
        var document = new PdfDocument();
        var drawing = document.AddPage().Drawing;

        // A thousand levels would exhaust the stack drawing the cells if the depth were not checked first (A06).
        var error = Assert.Throws<InvalidOperationException>(() => drawing.Fill(Square(), Nested(depth)));
        Assert.Contains("at most 8 deep", error.Message);
        Assert.Empty(PdfStructureChecker.Check(PdfPageReader.SaveBytes(document)));
    }

    [Fact]
    public void A_pattern_that_uses_finished_patterns_eight_deep_is_refused()
    {
        var drawing = new PdfDocument().AddPage().Drawing;
        PdfPattern pattern = Hatch();
        for (int level = 2; level <= 8; level++)
        {
            var inner = pattern;
            pattern = new PdfTilingPattern(4, 4, cell => cell.Fill(new PdfPath().AddRectangle(0, 0, 2, 2), inner));
            drawing.Fill(Square(), pattern);
        }

        var deepest = pattern;
        Assert.Throws<InvalidOperationException>(() => drawing.Fill(Square(), new PdfTilingPattern(4, 4, cell => cell.Fill(new PdfPath().AddRectangle(0, 0, 2, 2), deepest))));
    }

    [Fact]
    public void A_pattern_may_use_another_pattern_in_its_cell()
    {
        var inner = Hatch();
        var outer = new PdfTilingPattern(20, 20, cell => cell.Fill(new PdfPath().AddRectangle(0, 0, 10, 10), inner));

        var (file, _) = Draw(d => d.Fill(Square(), outer));

        Assert.Equal(2, Regex.Matches(file, "/PatternType 1").Count);
        Assert.Matches(@"/Resources << /Pattern << /P1 \d+ 0 R >> >>", file);
    }

    [Fact]
    public void The_cell_is_drawn_once_and_shared_by_every_fill()
    {
        int drawn = 0;
        var pattern = new PdfTilingPattern(10, 10, cell =>
        {
            drawn++;
            cell.Fill(new PdfPath().AddRectangle(0, 0, 5, 5), PdfColor.Black);
        });
        var document = new PdfDocument { CompressStreams = false };
        document.AddPage().Drawing.Fill(Square(), pattern);
        document.AddPage().Drawing.Fill(Square(), pattern);

        string file = Encoding.Latin1.GetString(PdfPageReader.SaveBytes(document));

        Assert.Equal(1, drawn);
        Assert.Single(Regex.Matches(file, "/PatternType 1"));
    }

    [Fact]
    public void Opacity_inside_a_cell_is_a_resource_of_the_cell()
    {
        var pattern = new PdfTilingPattern(10, 10, cell => cell.Fill(new PdfPath().AddRectangle(0, 0, 5, 5), PdfColor.Black, opacity: 0.5));

        var (file, _) = Draw(d => d.Fill(Square(), pattern));

        Assert.Matches(@"/Resources << /ExtGState << /GS1 \d+ 0 R >> >>", file);
        Assert.Contains("stream\nq\n/GS1 gs\n", file);
    }

    [Fact]
    public void The_pattern_stream_follows_stream_compression()
    {
        var document = new PdfDocument();
        document.AddPage().Drawing.Fill(Square(), Hatch());

        string file = Encoding.Latin1.GetString(PdfPageReader.SaveBytes(document));

        Assert.Matches(@"/PatternType 1 [^\n]*/Filter /FlateDecode >>", file);
    }

    [Fact]
    public void Invalid_pattern_values_are_refused()
    {
        var image = PdfImage.FromPixels(new byte[] { 0, 0, 0, 255 }, 1, 1);

        Assert.Equal("width", Assert.Throws<ArgumentOutOfRangeException>(() => new PdfTilingPattern(0, 1, _ => { })).ParamName);
        Assert.Equal("height", Assert.Throws<ArgumentOutOfRangeException>(() => new PdfTilingPattern(1, double.NaN, _ => { })).ParamName);
        Assert.Equal("drawCell", Assert.Throws<ArgumentNullException>(() => new PdfTilingPattern(1, 1, null!)).ParamName);
        Assert.Equal("image", Assert.Throws<ArgumentNullException>(() => new PdfImagePattern(null!, 1, 1)).ParamName);
        Assert.Equal("offsetX", Assert.Throws<ArgumentOutOfRangeException>(() => new PdfImagePattern(image, 1, 1, double.PositiveInfinity)).ParamName);
        var document = new PdfDocument();
        Assert.Equal("pattern", Assert.Throws<ArgumentNullException>(() => document.AddPage().Drawing.Fill(Square(), (PdfPattern)null!)).ParamName);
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

    private static PdfTilingPattern Hatch() =>
        new(10, 10, cell => cell.Stroke(new PdfPath().MoveTo(0, 0).LineTo(10, 10), PdfColor.Black));

    // A pattern whose cell fills the pattern below it at the given number of placements, to the given depth.
    private static PdfPattern Fanned(int depth, int breadth) => depth == 1
        ? Hatch()
        : new PdfTilingPattern(4, 4, cell =>
        {
            var inner = Fanned(depth - 1, breadth);
            for (int i = 0; i < breadth; i++)
            {
                cell.Translate(0.25, 0);
                cell.Fill(new PdfPath().AddRectangle(0, 0, 2, 2), inner);
            }
        });

    // A pattern whose cell fills with a pattern, and so on, depth patterns in all; each cell is drawn when first used.
    private static PdfPattern Nested(int depth) => depth == 1
        ? Hatch()
        : new PdfTilingPattern(4, 4, cell => cell.Fill(new PdfPath().AddRectangle(0, 0, 2, 2), Nested(depth - 1)));

    private static PdfPath Square() => new PdfPath().AddRectangle(10, 10, 50, 50);

    #endregion

    #endregion
}
