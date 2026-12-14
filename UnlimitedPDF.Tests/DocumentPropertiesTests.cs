using UnlimitedPDF;
using UnlimitedPDF.Models.Internal.Reading;
using UnlimitedPDF.Tests.Support;

namespace UnlimitedPDF.Tests;

/// <summary>
/// Document properties and language (AC-14, A-03): /Info in UTF-16BE when needed, /Lang, /DisplayDocTitle, and the
/// caller's values winning per field over copied metadata.
/// </summary>
public class DocumentPropertiesTests
{
    #region Methods

    #region Public Methods

    [Fact]
    public void Every_property_is_written_to_the_document_information()
    {
        var document = new PdfDocument
        {
            Title = "Annual report",
            Author = "Jane Doe",
            Subject = "Results",
            Keywords = "finance, 2026",
            Creator = "Report builder",
            CreationDate = new DateTimeOffset(2026, 12, 14, 9, 30, 5, TimeSpan.FromHours(5.5)),
            ModificationDate = new DateTimeOffset(2026, 12, 15, 18, 0, 0, TimeSpan.Zero)
        };
        document.AddPage();

        var (file, info) = Save(document);

        Assert.Equal("Annual report", Text(file, info, "Title"));
        Assert.Equal("Jane Doe", Text(file, info, "Author"));
        Assert.Equal("Results", Text(file, info, "Subject"));
        Assert.Equal("finance, 2026", Text(file, info, "Keywords"));
        Assert.Equal("Report builder", Text(file, info, "Creator"));
        Assert.Equal("D:20261214093005+05'30'", Text(file, info, "CreationDate"));
        Assert.Equal("D:20261215180000Z", Text(file, info, "ModDate"));
    }

    [Theory]
    [InlineData("वार्षिक रिपोर्ट")]
    [InlineData("التقرير السنوي")]
    [InlineData("Ünïcødé 📄")]
    public void Titles_in_any_script_round_trip(string title)
    {
        var document = new PdfDocument { Title = title, Author = title };
        document.AddPage();

        var (file, info) = Save(document);

        Assert.Equal(title, Text(file, info, "Title"));
        Assert.Equal(title, Text(file, info, "Author"));
    }

    [Fact]
    public void A_title_asks_viewers_to_show_it()
    {
        var document = new PdfDocument { Title = "Report", CompressStreams = false };
        document.AddPage();

        Assert.Contains("/ViewerPreferences << /DisplayDocTitle true >>", Encoding.Latin1.GetString(PdfPageReader.SaveBytes(document)));
    }

    [Theory]
    [InlineData("en")]
    [InlineData("en-US")]
    [InlineData("hi-IN")]
    [InlineData("zh-Hant-TW")]
    [InlineData("sr-Latn-RS")]
    public void A_language_tag_is_written_to_the_catalog(string tag)
    {
        var document = new PdfDocument { Language = tag };
        document.AddPage();

        string pdf = Encoding.Latin1.GetString(PdfPageReader.SaveBytes(document));

        Assert.Contains($"/Lang ({tag})", pdf);
        Assert.DoesNotContain("/DisplayDocTitle", pdf);
    }

    [Theory]
    [InlineData("")]
    [InlineData("e")]
    [InlineData("en_US")]
    [InlineData("en-")]
    [InlineData("en--US")]
    [InlineData("en) /Evil (x")]
    [InlineData("toolonglanguage")]
    [InlineData("en-toolongsubtag")]
    public void An_invalid_language_tag_is_refused(string tag)
    {
        var document = new PdfDocument();

        Assert.Throws<ArgumentException>(() => document.Language = tag);
        Assert.Null(document.Language);
    }

    [Fact]
    public void Text_with_pdf_syntax_is_kept_as_text()
    {
        const string title = ") /Author (x) >> endobj \\ (";
        var document = new PdfDocument { Title = title };
        document.AddPage();

        var (file, info) = Save(document);

        Assert.Equal(title, Text(file, info, "Title"));
        Assert.Null(info["Author"]);
    }

    [Fact]
    public void Unset_properties_write_what_was_written_before()
    {
        static byte[] Build(Action<PdfDocument> set)
        {
            var document = new PdfDocument();
            set(document);
            document.AddPage().AddText("Hello", 72, 720);
            return PdfPageReader.SaveBytes(document);
        }

        byte[] plain = Build(_ => { });
        byte[] cleared = Build(d => { d.Title = null; d.Language = null; d.CreationDate = null; });

        Assert.Equal(plain, cleared);
        string text = Encoding.Latin1.GetString(plain);
        Assert.DoesNotContain("/Info", text);
        Assert.DoesNotContain("/Lang", text);
        Assert.DoesNotContain("/ViewerPreferences", text);
    }

    [Fact]
    public void A_caller_title_wins_over_the_copied_one_and_the_copied_author_stays()
    {
        var source = PdfFile.FromBytes(SourceWithMetadata());
        var document = new PdfDocument { MetadataSource = source, Title = "New title" };
        document.AddPagesCore(source, new[] { 0 }, null, trimResources: true);

        var (file, info) = Save(document);

        Assert.Equal("New title", Text(file, info, "Title"));
        Assert.Equal("Jane", Text(file, info, "Author"));
        // Copied XMP would still carry the old title, so it is not referenced while a caller property is set.
        Assert.Null(file.Source.Catalog["Metadata"]);
    }

    [Fact]
    public void Copied_metadata_without_caller_properties_is_unchanged()
    {
        static byte[] Build(bool clear)
        {
            var source = PdfFile.FromBytes(SourceWithMetadata());
            var document = new PdfDocument { MetadataSource = source };
            if (clear) document.Title = null;
            document.AddPagesCore(source, new[] { 0 }, null, trimResources: true);
            return PdfPageReader.SaveBytes(document);
        }

        byte[] bytes = Build(false);
        var file = PdfFile.FromBytes(bytes);

        Assert.Equal(bytes, Build(true));
        Assert.NotNull(file.Source.Catalog["Metadata"]);
        Assert.Equal("Old title", Text(file, Assert.IsType<PdfReadDictionary>(file.Source.Objects.Resolve(file.Source.Objects.Trailer["Info"])), "Title"));
    }

    [Fact]
    public void Properties_set_between_saves_are_written_by_the_next_save()
    {
        var document = new PdfDocument();
        document.AddPage();
        PdfPageReader.SaveBytes(document);

        document.Title = "Second";
        var (file, info) = Save(document);
        document.Title = "Third";
        var (third, thirdInfo) = Save(document);

        Assert.Equal("Second", Text(file, info, "Title"));
        Assert.Equal("Third", Text(third, thirdInfo, "Title"));
    }

    [Fact]
    public void Clearing_every_property_between_saves_leaves_the_information_out()
    {
        // The object an earlier save wrote stays, emptied, but the trailer no longer points at it (review C-05).
        var document = new PdfDocument { Title = "First" };
        document.AddPage();
        Save(document);

        document.Title = null;
        var file = PdfFile.FromBytes(PdfPageReader.SaveBytes(document));

        Assert.False(file.Source.Objects.Trailer.ContainsKey("Info"));
    }

    [Fact]
    public void A_metadata_source_set_after_a_save_reuses_the_information_object()
    {
        // The copied information used to get a second object, leaving the first one, with the earlier title, in the
        // file without a reference (review C-05).
        var document = new PdfDocument { Title = "Earlier" };
        document.AddPage();
        Save(document);

        document.Title = null;
        document.MetadataSource = PdfFile.FromBytes(SourceWithMetadata());
        byte[] bytes = PdfPageReader.SaveBytes(document);
        var file = PdfFile.FromBytes(bytes);

        Assert.Equal("Old title", Text(file, Assert.IsType<PdfReadDictionary>(file.Source.Objects.Resolve(file.Source.Objects.Trailer["Info"])), "Title"));
        Assert.DoesNotContain(Convert.ToHexString(Encoding.ASCII.GetBytes("Earlier")), Encoding.Latin1.GetString(bytes), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Earlier", Encoding.Latin1.GetString(bytes), StringComparison.Ordinal);
    }

    #endregion

    #region Private Methods

    private static (PdfFile File, PdfReadDictionary Info) Save(PdfDocument document)
    {
        var file = PdfFile.FromBytes(PdfPageReader.SaveBytes(document));
        return (file, Assert.IsType<PdfReadDictionary>(file.Source.Objects.Resolve(file.Source.Objects.Trailer["Info"])));
    }

    private static byte[] SourceWithMetadata() => ReaderFixtureBuilder.Document(1, catalogEntries: "/Metadata 42 0 R ")
        .AddObject(40, "<< /Title (Old title) /Author (Jane) >>")
        .AddStream(42, "/Type /Metadata /Subtype /XML", Encoding.ASCII.GetBytes("<x:xmpmeta xmlns:x=\"adobe:ns:meta/\"/>"))
        .ToBytes(trailerEntries: "/Root 1 0 R /Info 40 0 R");

    private static string Text(PdfFile file, PdfReadDictionary info, string key)
    {
        byte[] bytes = Assert.IsType<PdfReadString>(file.Source.Objects.Resolve(info[key])).Bytes;
        return bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF
            ? Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2)
            : Encoding.Latin1.GetString(bytes);
    }

    #endregion

    #endregion
}
