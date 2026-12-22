using UnlimitedPDF;

namespace UnlimitedPDF.Tests;

/// <summary>
/// Clipping on the drawing surface (AC-06): clips nest, are placed where they were set, and end at restore.
/// </summary>
public class DrawingClipTests
{
    #region Methods

    #region Public Methods

    [Fact]
    public void A_clip_is_written_before_the_drawing_it_clips()
    {
        var (document, drawing) = Surface();
        drawing.Clip(new PdfPath().AddRectangle(0, 0, 100, 100));
        drawing.Fill(Square(), PdfColor.Black);

        Assert.StartsWith("q\n0 0 m\n100 0 l\n100 100 l\n0 100 l\nh\nW n\n0 0 0 rg\n", Content(document));
    }

    [Fact]
    public void The_even_odd_rule_writes_W_star()
    {
        var (document, drawing) = Surface();
        drawing.Clip(new PdfPath().AddRectangle(0, 0, 100, 100).AddRectangle(25, 25, 50, 50), PdfFillRule.EvenOdd);
        drawing.Fill(Square(), PdfColor.Black);

        Assert.Contains("h\nW* n\n", Content(document));
    }

    [Fact]
    public void Nested_clips_are_all_written_in_order()
    {
        var (document, drawing) = Surface();
        drawing.Clip(new PdfPath().AddRectangle(0, 0, 100, 100));
        drawing.Clip(new PdfPath().AddEllipse(10, 10, 80, 80), PdfFillRule.EvenOdd);
        drawing.Fill(Square(), PdfColor.Black);

        string content = Content(document);
        int first = content.IndexOf("W n\n", StringComparison.Ordinal);
        int second = content.IndexOf("W* n\n", StringComparison.Ordinal);
        int fill = content.IndexOf(" rg\n", StringComparison.Ordinal);
        Assert.True(first > 0 && second > first && fill > second, content);
    }

    [Fact]
    public void Drawing_after_restore_is_not_clipped()
    {
        var (document, drawing) = Surface();
        drawing.Save();
        drawing.Clip(new PdfPath().AddRectangle(0, 0, 100, 100));
        drawing.Fill(Square(), PdfColor.Black);
        drawing.Restore();
        drawing.Fill(Square(), new PdfColor(1, 0, 0));

        string content = Content(document);
        string last = content.Substring(content.LastIndexOf("q\n", StringComparison.Ordinal));
        Assert.DoesNotContain("W n", last);
        Assert.StartsWith("q\n1 0 0 rg\n", last);
    }

    [Fact]
    public void A_clip_stays_where_it_was_set_when_the_transform_changes_later()
    {
        var (document, drawing) = Surface();
        drawing.Translate(100, 50);
        drawing.Clip(new PdfPath().AddRectangle(0, 0, 10, 10));
        drawing.Scale(3, 3);
        drawing.Fill(Square(), PdfColor.Black);

        // The clip is written in page space (moved by 100, 50); only the fill gets the current matrix.
        Assert.StartsWith("q\n100 50 m\n110 50 l\n110 60 l\n100 60 l\nh\nW n\n3 0 0 3 100 50 cm\n", Content(document));
    }

    [Fact]
    public void A_top_left_clip_is_placed_in_page_space()
    {
        var document = new PdfDocument();
        var drawing = document.AddPage(200, 300).GetDrawing(PdfDrawingOrigin.TopLeft);
        drawing.Clip(new PdfPath().AddRectangle(0, 0, 50, 20));
        drawing.Fill(Square(), PdfColor.Black);

        Assert.StartsWith("q\n0 300 m\n50 300 l\n50 280 l\n0 280 l\nh\nW n\n1 0 0 -1 0 300 cm\n", Content(document));
    }

    [Fact]
    public void A_clip_with_nothing_drawn_after_it_writes_nothing()
    {
        var (document, drawing) = Surface();
        drawing.Clip(new PdfPath().AddRectangle(0, 0, 100, 100));

        Assert.DoesNotContain("W n", Content(document));
    }

    [Fact]
    public void A_clipped_file_passes_the_structure_check()
    {
        var (document, drawing) = Surface();
        drawing.Save();
        drawing.Clip(new PdfPath().AddEllipse(0, 0, 100, 100));
        drawing.Fill(Square(), PdfColor.Black, opacity: 0.5);

        PdfPageReader.SaveBytes(document);
    }

    [Fact]
    public void An_invalid_clip_is_refused()
    {
        var (_, drawing) = Surface();

        Assert.Throws<ArgumentNullException>(() => drawing.Clip(null!));
        Assert.Throws<ArgumentException>(() => drawing.Clip(new PdfPath()));
        Assert.Throws<ArgumentOutOfRangeException>(() => drawing.Clip(Square(), (PdfFillRule)9));
    }

    #endregion

    #region Private Methods

    private static string Content(PdfDocument document)
    {
        document.CompressStreams = false;
        return PdfPageReader.Save(document)[0].Content;
    }

    private static PdfPath Square() => new PdfPath().AddRectangle(10, 10, 50, 50);

    private static (PdfDocument Document, PdfPageDrawing Drawing) Surface()
    {
        var document = new PdfDocument();
        return (document, document.AddPage().Drawing);
    }

    #endregion

    #endregion
}
