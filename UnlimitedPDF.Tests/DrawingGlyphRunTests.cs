using UnlimitedPDF;
using UnlimitedPDF.Tests.Support;

namespace UnlimitedPDF.Tests;

/// <summary>
/// Public glyph runs on the drawing surface (AC-11, AC-12): positioned glyph codes, one colour per run, and text that
/// copies back through ToUnicode or ActualText.
/// </summary>
public class DrawingGlyphRunTests
{
    #region Methods

    #region Public Methods

    [Fact]
    public void Kerned_latin_moves_glyphs_by_the_caller_advances()
    {
        var (font, g) = Font("AV");
        // Each glyph is 600 units wide (6 points at 10 points); the caller kerns V 0.5 points closer.
        var run = new PdfGlyphRun(new[] { g['A'], g['V'] }, new[] { 5.5, 6.0 }, "AV", new[] { 0, 1 });

        var (content, text) = Draw(d => d.DrawGlyphs(font, 10, run, 72, 700, PdfColor.Black));

        Assert.Contains($"BT /E1 10 Tf 1 0 0 1 72 700 Tm\n[<{g['A']:X4}> 50 <{g['V']:X4}>] TJ\nET\n", content);
        Assert.DoesNotContain("ActualText", content);
        Assert.Equal("AV", text);
    }

    [Fact]
    public void Offsets_move_glyphs_across_and_up()
    {
        var (font, g) = Font("ab");
        var run = new PdfGlyphRun(new[] { g['a'], g['b'] }, new[] { 6.0, 6.0 }, "ab", new[] { 0, 1 }, offsetsX: new[] { 0, 1.0 }, offsetsY: new[] { 0, 2.5 });

        var (content, _) = Draw(d => d.DrawGlyphs(font, 10, run, 0, 0, PdfColor.Black));

        Assert.True(content.Contains($"[<{g['a']:X4}>] TJ\n2.5 Ts\n[-100 <{g['b']:X4}>] TJ\n0 Ts\nET", StringComparison.Ordinal), content);
        Assert.Contains($"[<{g['a']:X4}>] TJ\n2.5 Ts\n[-100 <{g['b']:X4}>] TJ\n0 Ts\nET", content);
    }

    [Fact]
    public void A_combining_mark_cluster_copies_glyph_by_glyph()
    {
        var (font, g) = Font("é");
        var run = new PdfGlyphRun(new[] { g['e'], g['́'] }, new[] { 6.0, 0 }, "é", new[] { 0, 0 }, offsetsX: new[] { 0, -4.0 });

        var (content, text, toUnicode) = DrawWithMap(d => d.DrawGlyphs(font, 10, run, 0, 0, PdfColor.Black));

        // Each glyph of the cluster is the character the font maps it to, in order, so no span is needed.
        Assert.Equal("e", toUnicode[g['e']]);
        Assert.Equal("́", toUnicode[g['́']]);
        Assert.DoesNotContain("ActualText", content);
        Assert.Equal("é", text);
    }

    [Fact]
    public void A_reordered_multi_glyph_cluster_copies_through_actual_text()
    {
        // Devanagari ki: the vowel sign is drawn before the consonant it follows in the text.
        var (font, g) = Font("कि");
        var run = new PdfGlyphRun(new[] { g['ि'], g['क'] }, new[] { 3.0, 6.0 }, "कि", new[] { 0, 0 });

        var (content, text) = Draw(d => d.DrawGlyphs(font, 10, run, 0, 0, PdfColor.Black));

        Assert.StartsWith("q\n0 0 0 rg\n/Span << /ActualText <FEFF0915093F> >> BDC\nBT", content);
        Assert.EndsWith("ET\nEMC\nQ", content);
        Assert.Equal("कि", text);
    }

    [Fact]
    public void A_devanagari_conjunct_glyph_maps_to_its_three_letters()
    {
        var builder = new TestFontBuilder();
        int conjunct = builder.AddGlyph(700, TestFontBuilder.Box(10, 0, 690, 700));
        var font = PdfFont.FromBytes(builder.Build());
        var run = new PdfGlyphRun(new[] { conjunct }, new[] { 7.0 }, "क्ष", new[] { 0 });

        var (content, text, toUnicode) = DrawWithMap(d => d.DrawGlyphs(font, 10, run, 0, 0, PdfColor.Black));

        Assert.DoesNotContain("ActualText", content);
        Assert.Equal("क्ष", toUnicode[conjunct]);
        Assert.Equal("क्ष", text);
    }

    [Fact]
    public void An_ffi_ligature_copies_as_three_letters()
    {
        var builder = new TestFontBuilder();
        int ligature = builder.AddGlyph(900, TestFontBuilder.Box(10, 0, 890, 700));
        var font = PdfFont.FromBytes(builder.Build());
        var run = new PdfGlyphRun(new[] { ligature }, new[] { 9.0 }, "ffi", new[] { 0 });

        var (_, text, toUnicode) = DrawWithMap(d => d.DrawGlyphs(font, 10, run, 0, 0, PdfColor.Black));

        Assert.Equal("ffi", toUnicode[ligature]);
        Assert.Equal("ffi", text);
    }

    [Fact]
    public void Arabic_drawn_right_to_left_copies_in_reading_order()
    {
        var (font, g) = Font("سلم");
        // Drawn left to right, so the last letter comes first; clusters point back into the logical text.
        var run = new PdfGlyphRun(new[] { g['م'], g['ل'], g['س'] }, new[] { 6.0, 6.0, 6.0 }, "سلم", new[] { 2, 1, 0 });

        var (content, text) = Draw(d => d.DrawGlyphs(font, 10, run, 0, 0, PdfColor.Black));

        Assert.Contains("/ActualText <FEFF063306440645>", content);
        Assert.Equal("سلم", text);
    }

    [Fact]
    public void A_glyph_run_turns_with_the_path_and_picture_drawn_under_the_same_rotation()
    {
        // A text frame rotated 30 degrees around its centre (AC-05; review S-09): the rectangle, the picture and the
        // glyph run are each written under the one rotation matrix, and the run still reads back as its text.
        var (font, g) = Font("AV");
        var run = new PdfGlyphRun(new[] { g['A'], g['V'] }, new[] { 6.0, 6.0 }, "AV", new[] { 0, 1 });
        var rotation = PdfMatrix.CreateRotation(30, 150, 400);
        string cm = string.Join(" ", new[] { rotation.A, rotation.B, rotation.C, rotation.D, rotation.E, rotation.F }.Select(UnlimitedPDF.Models.Internal.PdfNumber.Format)) + " cm\n";

        var (content, text) = Draw(d =>
        {
            d.Rotate(30, 150, 400);
            d.Fill(new PdfPath().AddRectangle(100, 380, 100, 40), PdfColor.Black);
            d.DrawImage(PdfImage.FromFile(Fixtures.Jpeg("rgb-baseline.jpg")), 100, 380, 20, 20);
            d.DrawGlyphs(font, 10, run, 130, 396, PdfColor.White);
        });

        Assert.Equal(3, System.Text.RegularExpressions.Regex.Matches(content, System.Text.RegularExpressions.Regex.Escape("q\n" + cm)).Count);
        int glyphs = content.IndexOf("BT /E1 10 Tf 1 0 0 1 130 396 Tm", StringComparison.Ordinal);
        Assert.True(glyphs > content.LastIndexOf("q\n" + cm, StringComparison.Ordinal), "the run is drawn inside the rotation");
        Assert.Equal("AV", text);
    }

    [Fact]
    public void A_glyph_drawn_first_without_text_of_its_own_can_be_mapped_later()
    {
        // Glyph 0 comes last in its cluster, with no text of its own; that must not fix its meaning as empty, which
        // forced every later run of it into an ActualText span and left it out of the font's map (review C-09).
        var (font, g) = Font("a");
        var first = new PdfGlyphRun(new[] { g['a'], 0 }, new[] { 6.0, 0.0 }, "a", new[] { 0, 1 });
        var second = new PdfGlyphRun(new[] { 0 }, new[] { 6.0 }, "x", new[] { 0 });

        var (content, _, toUnicode) = DrawWithMap(d =>
        {
            d.DrawGlyphs(font, 10, first, 0, 0, PdfColor.Black);
            d.DrawGlyphs(font, 10, second, 0, 20, PdfColor.Black);
        });

        Assert.DoesNotContain("ActualText", content);
        Assert.Equal("x", toUnicode[0]);
    }

    [Fact]
    public void A_glyph_seen_again_with_other_text_copies_through_actual_text()
    {
        var (font, g) = Font("a");
        var first = new PdfGlyphRun(new[] { g['a'] }, new[] { 6.0 }, "a", new[] { 0 });
        var second = new PdfGlyphRun(new[] { g['a'] }, new[] { 6.0 }, "ɑ", new[] { 0 });

        var (content, _) = Draw(d =>
        {
            d.DrawGlyphs(font, 10, first, 0, 0, PdfColor.Black);
            d.DrawGlyphs(font, 10, second, 0, 20, PdfColor.Black);
        });

        Assert.Single(System.Text.RegularExpressions.Regex.Matches(content, "ActualText"));
        Assert.Contains("/ActualText <FEFF0251>", content);
    }

    [Fact]
    public void A_weight_instance_of_a_variable_font_is_accepted()
    {
        var builder = new TestFontBuilder { WeightAxis = (100, 400, 900) };
        int glyph = builder.AddGlyph(600, TestFontBuilder.Box(40, 0, 560, 700));
        builder.Map('A', glyph);
        builder.AddWeightDeltas(glyph, new (short, short)[] { (0, 0), (0, 0), (100, 0), (100, 0), (0, 0), (100, 0), (0, 0), (0, 0) });
        var font = PdfFont.FromBytes(builder.Build(), new PdfFontLoadOptions { Weight = 650 });
        var run = new PdfGlyphRun(new[] { glyph }, new[] { 6.5 }, "A", new[] { 0 });

        var document = new PdfDocument();
        document.AddPage().Drawing.DrawGlyphs(font, 10, run, 0, 0, PdfColor.Black);
        var embedded = Assert.Single(PdfInspector.Read(PdfPageReader.SaveBytes(document)).Fonts());

        Assert.Equal(650, font.Weight);
        Assert.Equal(650, embedded.Widths[glyph]);
    }

    [Fact]
    public void Colour_and_opacity_apply_to_the_run_only()
    {
        var (font, g) = Font("a");
        var run = new PdfGlyphRun(new[] { g['a'] }, new[] { 6.0 }, "a", new[] { 0 });

        var (content, _) = Draw(d => d.DrawGlyphs(font, 10, run, 0, 0, new PdfColor(1, 0, 0), opacity: 0.5));

        Assert.StartsWith("q\n/GS1 gs\n1 0 0 rg\nBT", content);
        Assert.EndsWith("ET\nQ", content);
    }

    [Fact]
    public void A_top_left_run_stays_upright()
    {
        var (font, g) = Font("a");
        var document = new PdfDocument { CompressStreams = false };
        var run = new PdfGlyphRun(new[] { g['a'] }, new[] { 6.0 }, "a", new[] { 0 });
        document.AddPage(200, 300).GetDrawing(PdfDrawingOrigin.TopLeft).DrawGlyphs(font, 10, run, 20, 40, PdfColor.Black);

        string content = PdfPageReader.Save(document)[0].Content;

        Assert.Contains("1 0 0 -1 0 300 cm\n0 0 0 rg\nBT /E1 10 Tf 1 0 0 -1 20 40 Tm\n", content);
    }

    [Fact]
    public void Text_with_parentheses_and_backslashes_is_written_as_hex()
    {
        var (font, g) = Font("a");
        const string text = ") Tj (\\x\\) BT";
        var run = new PdfGlyphRun(new[] { g['a'], g['a'] }, new[] { 6.0, 6.0 }, text, new[] { 0, 0 });

        var (content, extracted) = Draw(d => d.DrawGlyphs(font, 10, run, 0, 0, PdfColor.Black));

        Assert.Contains("/ActualText <FEFF" + Convert.ToHexString(Encoding.BigEndianUnicode.GetBytes(text)) + ">", content);
        Assert.DoesNotContain(text, content);
        Assert.Equal(text, extracted);
    }

    [Fact]
    public void A_glyph_not_in_the_font_is_refused()
    {
        var (font, g) = Font("a");
        var run = new PdfGlyphRun(new[] { 5000 }, new[] { 6.0 }, "a", new[] { 0 });
        var document = new PdfDocument();

        var error = Assert.Throws<ArgumentOutOfRangeException>(() => document.AddPage().Drawing.DrawGlyphs(font, 10, run, 0, 0, PdfColor.Black));

        Assert.Equal("run", error.ParamName);
    }

    [Fact]
    public void Lists_of_the_wrong_length_and_bad_values_are_refused()
    {
        Assert.Equal("advances", Assert.Throws<ArgumentException>(() => new PdfGlyphRun(new[] { 1, 2 }, new[] { 1.0 }, "ab", new[] { 0, 1 })).ParamName);
        Assert.Equal("clusters", Assert.Throws<ArgumentException>(() => new PdfGlyphRun(new[] { 1 }, new[] { 1.0 }, "a", new[] { 0, 1 })).ParamName);
        Assert.Equal("offsetsY", Assert.Throws<ArgumentException>(() => new PdfGlyphRun(new[] { 1 }, new[] { 1.0 }, "a", new[] { 0 }, offsetsY: new double[2])).ParamName);
        Assert.Equal("glyphIds", Assert.Throws<ArgumentOutOfRangeException>(() => new PdfGlyphRun(new[] { -1 }, new[] { 1.0 }, "a", new[] { 0 })).ParamName);
        Assert.Equal("clusters", Assert.Throws<ArgumentOutOfRangeException>(() => new PdfGlyphRun(new[] { 1 }, new[] { 1.0 }, "a", new[] { 2 })).ParamName);
        Assert.Equal("advances", Assert.Throws<ArgumentOutOfRangeException>(() => new PdfGlyphRun(new[] { 1 }, new[] { double.NaN }, "a", new[] { 0 })).ParamName);
        Assert.Equal("text", Assert.Throws<ArgumentNullException>(() => new PdfGlyphRun(new[] { 1 }, new[] { 1.0 }, null!, new[] { 0 })).ParamName);

        var (font, g) = Font("a");
        var run = new PdfGlyphRun(new[] { g['a'] }, new[] { 6.0 }, "a", new[] { 0 });
        var drawing = new PdfDocument().AddPage().Drawing;
        Assert.Equal("fontSize", Assert.Throws<ArgumentOutOfRangeException>(() => drawing.DrawGlyphs(font, 0, run, 0, 0, PdfColor.Black)).ParamName);
        Assert.Equal("font", Assert.Throws<ArgumentNullException>(() => drawing.DrawGlyphs(null!, 10, run, 0, 0, PdfColor.Black)).ParamName);
        Assert.Equal("y", Assert.Throws<ArgumentOutOfRangeException>(() => drawing.DrawGlyphs(font, 10, run, 0, double.NaN, PdfColor.Black)).ParamName);
    }

    [Fact]
    public void A_run_in_a_pattern_cell_is_refused()
    {
        var (font, g) = Font("a");
        var run = new PdfGlyphRun(new[] { g['a'] }, new[] { 6.0 }, "a", new[] { 0 });
        var pattern = new PdfTilingPattern(10, 10, cell => cell.DrawGlyphs(font, 10, run, 0, 0, PdfColor.Black));
        var document = new PdfDocument();

        Assert.Throws<InvalidOperationException>(() => document.AddPage().Drawing.Fill(new PdfPath().AddRectangle(0, 0, 10, 10), pattern));
    }

    [Fact]
    public void An_empty_run_draws_nothing()
    {
        var (font, _) = Font("a");
        var document = new PdfDocument { CompressStreams = false };
        document.AddPage().Drawing.DrawGlyphs(font, 10, new PdfGlyphRun(Array.Empty<int>(), Array.Empty<double>(), string.Empty, Array.Empty<int>()), 0, 0, PdfColor.Black);

        Assert.DoesNotContain("BT", PdfPageReader.Save(document)[0].Content);
    }

    [Fact]
    public void The_lists_are_copied()
    {
        var glyphs = new List<int> { 1 };
        var run = new PdfGlyphRun(glyphs, new[] { 1.0 }, "a", new[] { 0 });
        glyphs[0] = 7;

        Assert.Equal(1, run.GlyphIds[0]);
    }

    #endregion

    #region Private Methods

    private static (string Content, string Text) Draw(Action<PdfPageDrawing> draw)
    {
        var (content, text, _) = DrawWithMap(draw);
        return (content, text);
    }

    private static (string Content, string Text, Dictionary<int, string> ToUnicode) DrawWithMap(Action<PdfPageDrawing> draw)
    {
        var document = new PdfDocument { CompressStreams = false };
        draw(document.AddPage().Drawing);
        byte[] bytes = PdfPageReader.SaveBytes(document);
        var inspector = PdfInspector.Read(bytes);
        var errors = new List<string>();
        string text = string.Concat(inspector.PageText(errors)[0].Split('\n').Take(1));
        Assert.Empty(errors);
        return (PdfPageReader.Read(bytes)[0].Content, text, inspector.Fonts()[0].ToUnicode);
    }

    private static (PdfFont Font, Dictionary<char, int> Glyphs) Font(string characters)
    {
        var builder = new TestFontBuilder();
        builder.MapCharacters(characters);
        var font = PdfFont.FromBytes(builder.Build());
        return (font, characters.Distinct().ToDictionary(c => c, c => font.Font.CharacterMap.GlyphFor(c)));
    }

    #endregion

    #endregion
}
