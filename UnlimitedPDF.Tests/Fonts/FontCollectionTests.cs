using UnlimitedPDF;
using UnlimitedPDF.Tests.Support;

namespace UnlimitedPDF.Tests.Fonts;

/// <summary>
/// Font collections by face index and the embedding-permission query (AC-13, WR-044, PR-022).
/// </summary>
public class FontCollectionTests
{
    #region Methods

    #region Public Methods

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Each_face_of_a_collection_loads_embeds_and_subsets(bool cff)
    {
        byte[] collection = FontCollectionBuilder.Build(Face("Alpha Sans", "AB", cff), Face("Beta Serif", "XY", cff));

        var first = PdfFont.FromBytes(collection);
        var second = PdfFont.FromBytes(collection, new PdfFontLoadOptions { FaceIndex = 1 });

        Assert.Equal("Alpha Sans", first.FamilyName);
        Assert.Equal("Beta Serif", second.FamilyName);

        var document = new PdfDocument();
        var page = document.AddPage();
        page.AddText("A", first, 72, 700);
        page.AddText("Y", second, 72, 680);
        var fonts = PdfInspector.Read(PdfPageReader.SaveBytes(document)).Fonts();

        Assert.Equal(2, fonts.Count);
        Assert.Contains(fonts, f => f.BaseFont.Contains("+AlphaSans", StringComparison.Ordinal) && f.ToUnicode.Values.SequenceEqual(new[] { "A" }));
        Assert.Contains(fonts, f => f.BaseFont.Contains("+BetaSerif", StringComparison.Ordinal) && f.ToUnicode.Values.SequenceEqual(new[] { "Y" }));
        // Each face is subset to the one glyph it draws (and .notdef).
        Assert.All(fonts, f => Assert.True(f.GlyphsWithOutlines.Count <= 2, f.BaseFont));
    }

    [Fact]
    public void A_collection_loads_its_first_face_without_an_index()
    {
        byte[] collection = FontCollectionBuilder.Build(Face("Alpha Sans", "A"), Face("Beta Serif", "A"));

        Assert.Equal("Alpha Sans", PdfFont.FromBytes(collection).FamilyName);
    }

    [Fact]
    public void A_face_index_outside_the_collection_is_refused()
    {
        byte[] collection = FontCollectionBuilder.Build(Face("Alpha Sans", "A"), Face("Beta Serif", "A"));

        var error = Assert.Throws<ArgumentOutOfRangeException>(() => PdfFont.FromBytes(collection, new PdfFontLoadOptions { FaceIndex = 2 }));

        Assert.Equal("options", error.ParamName);
        Assert.Contains("holds 2 faces, numbered 0 to 1", error.Message);
        Assert.Contains("PdfFontLoadOptions.FaceIndex", error.Message);
    }

    [Fact]
    public void A_single_font_has_only_face_0()
    {
        byte[] font = Face("Alpha Sans", "A");

        Assert.Equal("Alpha Sans", PdfFont.FromBytes(font, new PdfFontLoadOptions { FaceIndex = 0 }).FamilyName);
        Assert.Contains("holds one face", Assert.Throws<ArgumentOutOfRangeException>(() => PdfFont.FromBytes(font, new PdfFontLoadOptions { FaceIndex = 1 })).Message);
    }

    [Fact]
    public void A_file_that_is_not_a_font_says_so_whatever_the_face_index()
    {
        // The face is checked after the file type, so a web font is reported as one (review C-04).
        byte[] woff = new byte[64];
        "wOFF"u8.CopyTo(woff);

        var error = Assert.Throws<PdfFontException>(() => PdfFont.FromBytes(woff, new PdfFontLoadOptions { FaceIndex = 1 }));
        Assert.Contains("web font", error.Message);
        Assert.Throws<PdfFontException>(() => PdfFont.GetEmbeddingPermission(woff, 1));
        Assert.Equal("faceIndex", Assert.Throws<ArgumentOutOfRangeException>(() => PdfFont.GetEmbeddingPermission(Face("Alpha Sans", "A"), 1)).ParamName);
    }

    [Fact]
    public void A_negative_face_index_is_refused_when_set()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfFontLoadOptions { FaceIndex = -1 });
    }

    [Theory]
    [InlineData(0u)]
    [InlineData(5000u)]
    public void A_collection_with_a_bad_face_count_is_damaged(uint count)
    {
        byte[] collection = FontCollectionBuilder.Build(Face("Alpha Sans", "A"));
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(collection.AsSpan(8), count);

        Assert.Equal(PdfFontErrorReason.CorruptData, Assert.Throws<PdfFontException>(() => PdfFont.FromBytes(collection)).Reason);
    }

    [Fact]
    public void A_face_offset_outside_the_file_is_damaged()
    {
        byte[] collection = FontCollectionBuilder.Build(Face("Alpha Sans", "A"));
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(collection.AsSpan(12), (uint)collection.Length);

        Assert.Equal(PdfFontErrorReason.CorruptData, Assert.Throws<PdfFontException>(() => PdfFont.FromBytes(collection)).Reason);
    }

    [Theory]
    [InlineData((ushort)0x0000, PdfFontEmbeddingPermission.Installable, true, false, true)]
    [InlineData((ushort)0x0002, PdfFontEmbeddingPermission.Restricted, true, false, false)]
    [InlineData((ushort)0x0004, PdfFontEmbeddingPermission.PreviewAndPrint, true, false, true)]
    [InlineData((ushort)0x0008, PdfFontEmbeddingPermission.Editable, true, false, true)]
    [InlineData((ushort)0x0104, PdfFontEmbeddingPermission.PreviewAndPrint, false, false, true)]
    [InlineData((ushort)0x0200, PdfFontEmbeddingPermission.Installable, true, true, false)]
    [InlineData((ushort)0x000C, PdfFontEmbeddingPermission.Editable, true, false, true)] // the least restrictive applies
    public void The_embedding_permission_is_read_without_loading(ushort fsType, PdfFontEmbeddingPermission permission, bool subsetting, bool bitmapOnly, bool canEmbed)
    {
        var builder = new TestFontBuilder { FsType = fsType };
        builder.MapCharacters("A");

        var embedding = PdfFont.GetEmbeddingPermission(builder.Build());

        Assert.Equal(permission, embedding.Permission);
        Assert.Equal(subsetting, embedding.AllowsSubsetting);
        Assert.Equal(bitmapOnly, embedding.BitmapOnly);
        Assert.Equal(canEmbed, embedding.CanEmbed);
    }

    [Fact]
    public void The_permission_query_agrees_with_loading()
    {
        foreach (ushort fsType in new ushort[] { 0x0000, 0x0002, 0x0004, 0x0008, 0x0100, 0x0200 })
        {
            var builder = new TestFontBuilder { FsType = fsType };
            builder.MapCharacters("A");
            byte[] data = builder.Build();

            bool loads = Record.Exception(() => PdfFont.FromBytes(data)) is null;

            Assert.Equal(loads, PdfFont.GetEmbeddingPermission(data).CanEmbed);
        }
    }

    [Fact]
    public void The_permission_of_a_collection_face_is_read_by_index()
    {
        var restricted = new TestFontBuilder("Beta Serif") { FsType = 0x0002 };
        restricted.MapCharacters("A");
        byte[] collection = FontCollectionBuilder.Build(Face("Alpha Sans", "A"), restricted.Build());

        Assert.True(PdfFont.GetEmbeddingPermission(collection).CanEmbed);
        Assert.Equal(PdfFontEmbeddingPermission.Restricted, PdfFont.GetEmbeddingPermission(collection, 1).Permission);
        Assert.Equal("faceIndex", Assert.Throws<ArgumentOutOfRangeException>(() => PdfFont.GetEmbeddingPermission(collection, 2)).ParamName);
    }

    [Fact]
    public void The_permission_query_checks_its_input()
    {
        Assert.Throws<ArgumentNullException>(() => PdfFont.GetEmbeddingPermission(null!));
        // The size limit is the one a load would use (review R-C07).
        byte[] font = Face("Alpha Sans", "A");
        Assert.Equal(PdfFontErrorReason.TooLarge, Assert.Throws<PdfFontException>(() => PdfFont.GetEmbeddingPermission(font, maxFileSize: font.Length - 1)).Reason);
        Assert.True(PdfFont.GetEmbeddingPermission(font, maxFileSize: font.Length).CanEmbed);
        Assert.Equal("maxFileSize", Assert.Throws<ArgumentOutOfRangeException>(() => PdfFont.GetEmbeddingPermission(font, maxFileSize: 0)).ParamName);
        Assert.Equal(PdfFontErrorReason.UnsupportedFormat, Assert.Throws<PdfFontException>(() => PdfFont.GetEmbeddingPermission(new byte[16])).Reason);
    }

    #endregion

    #region Private Methods

    private static byte[] Face(string family, string characters, bool cff = false)
    {
        var builder = new TestFontBuilder(family) { Cff = cff };
        builder.MapCharacters(characters);
        return builder.Build();
    }

    #endregion

    #endregion
}
