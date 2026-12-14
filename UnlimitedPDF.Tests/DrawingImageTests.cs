using System.Text.RegularExpressions;
using UnlimitedPDF;
using UnlimitedPDF.Tests.Support;

namespace UnlimitedPDF.Tests;

/// <summary>
/// Pictures through the drawing surface and raw pixels (AC-09, AC-10, AC-27).
/// </summary>
public class DrawingImageTests
{
    #region Methods

    #region Public Methods

    [Fact]
    public void A_picture_is_cropped_rotated_and_faded_with_the_surface()
    {
        var document = new PdfDocument { CompressStreams = false };
        var drawing = document.AddPage().Drawing;
        var image = PdfImage.FromPixels(Solid(10, 10, 200, 100, 50, 255), 10, 10);

        drawing.Save();
        drawing.Rotate(15, 150, 150);
        // Crop 20% from each side of a 100 x 100 box.
        drawing.Clip(new PdfPath().AddRectangle(120, 120, 60, 60));
        drawing.DrawImage(image, 100, 100, 100, 100, opacity: 0.7);
        drawing.Restore();

        byte[] bytes = PdfPageReader.SaveBytes(document);
        string file = Encoding.Latin1.GetString(bytes).Replace("\r\n", "\n");
        string content = PdfPageReader.Read(bytes)[0].Content;
        Assert.Contains("W n\n", content);
        Assert.Contains("/GS1 gs\n100 0 0 100 100 100 cm\n/Im1 Do\n", content);
        Assert.Contains("<< /Type /ExtGState /ca 0.7 >>", file);
        Assert.Matches(@"cm\n/GS1 gs", content);
    }

    [Fact]
    public void A_top_left_picture_stays_upright()
    {
        var document = new PdfDocument { CompressStreams = false };
        var drawing = document.AddPage(400, 400).GetDrawing(PdfDrawingOrigin.TopLeft);

        drawing.DrawImage(PdfImage.FromPixels(Solid(2, 2, 0, 0, 0, 255), 2, 2), 10, 20, 100, 50);

        string content = PdfPageReader.Save(document)[0].Content;
        // Surface flip [1 0 0 -1 0 400], then the box flipped back: the image's top edge is at y = 20 from the top.
        Assert.Contains("1 0 0 -1 0 400 cm\n100 0 0 -50 10 70 cm\n/Im1 Do\n", content);
    }

    [Fact]
    public void Opaque_raw_pixels_write_no_soft_mask()
    {
        var document = new PdfDocument { CompressStreams = false };
        document.AddPage().Drawing.DrawImage(PdfImage.FromPixels(Solid(4, 4, 10, 20, 30, 255), 4, 4), 0, 0, 40, 40);

        string file = Text(document);
        Assert.DoesNotContain("/SMask", file);
        Assert.Contains("/ColorSpace /DeviceRGB", file);
    }

    [Fact]
    public void A_transparent_pixel_writes_one_soft_mask()
    {
        var document = new PdfDocument { CompressStreams = false };
        var pixels = Solid(4, 4, 10, 20, 30, 255);
        pixels[3] = 0;
        document.AddPage().Drawing.DrawImage(PdfImage.FromPixels(pixels, 4, 4), 0, 0, 40, 40);

        string file = Text(document);
        Assert.Single(Regex.Matches(file, @"/SMask \d+ 0 R"));
        Assert.Contains("/ColorSpace /DeviceGray", file);
    }

    [Fact]
    public void The_same_pixels_placed_three_times_are_stored_once()
    {
        var document = new PdfDocument { CompressStreams = false };
        var drawing = document.AddPage().Drawing;
        for (int i = 0; i < 3; i++)
        {
            // A new image from the same pixels each time.
            drawing.DrawImage(PdfImage.FromPixels(Solid(3, 3, 1, 2, 3, 255), 3, 3), i * 50, 0, 40, 40);
        }

        string file = Text(document);
        Assert.Single(Regex.Matches(file, @"/Subtype /Image"));
        Assert.Equal(3, Regex.Matches(file, @"/Im1 Do").Count);
    }

    [Fact]
    public void A_picture_through_the_surface_and_one_added_to_the_page_share_one_object()
    {
        var document = new PdfDocument { CompressStreams = false };
        var page = document.AddPage();
        var image = PdfImage.FromPixels(Solid(3, 3, 1, 2, 3, 255), 3, 3);
        page.AddImage(image, 0, 0, 30, 30);
        page.Drawing.DrawImage(image, 50, 50, 30, 30);

        Assert.Single(Regex.Matches(Text(document), @"/Subtype /Image"));
    }

    [Fact]
    public void Pixels_over_the_limit_are_refused_with_the_existing_message()
    {
        var error = Assert.Throws<PdfImageException>(() => PdfImage.FromPixels(new byte[4], 10_001, 10_000));

        Assert.Equal(PdfImageErrorReason.TooLarge, error.Reason);
        Assert.Contains("above the limit of 100,000,000 pixels", error.Message);
    }

    [Fact]
    public void The_pixel_limit_can_be_raised_or_lowered_for_one_load()
    {
        Assert.Throws<PdfImageException>(() => PdfImage.FromPixels(Solid(11, 10, 0, 0, 0, 255), 11, 10, new PdfImageLoadOptions { MaxPixels = 100 }));

        var image = PdfImage.FromPixels(Solid(11, 10, 0, 0, 0, 255), 11, 10, new PdfImageLoadOptions { MaxPixels = 110 });
        Assert.Equal(11, image.PixelWidth);
        Assert.Equal(10, image.PixelHeight);
    }

    [Fact]
    public void Wrong_pixel_input_is_refused()
    {
        Assert.Throws<ArgumentNullException>(() => PdfImage.FromPixels(null!, 1, 1));
        Assert.Equal("width", Assert.Throws<ArgumentOutOfRangeException>(() => PdfImage.FromPixels(new byte[4], 0, 1)).ParamName);
        Assert.Equal("height", Assert.Throws<ArgumentOutOfRangeException>(() => PdfImage.FromPixels(new byte[4], 1, -1)).ParamName);
        Assert.Equal("rgba", Assert.Throws<ArgumentException>(() => PdfImage.FromPixels(new byte[5], 1, 1)).ParamName);
    }

    [Fact]
    public void Changing_the_pixel_array_afterwards_does_not_change_the_image()
    {
        static string Draw(byte[] pixels, bool change)
        {
            var document = new PdfDocument();
            var image = PdfImage.FromPixels(pixels, 2, 2);
            if (change) pixels[0] = 99;
            document.AddPage().Drawing.DrawImage(image, 0, 0, 10, 10);
            return Convert.ToBase64String(PdfPageReader.SaveBytes(document));
        }

        Assert.Equal(Draw(Solid(2, 2, 5, 5, 5, 255), false), Draw(Solid(2, 2, 5, 5, 5, 255), true));
    }

    [Fact]
    public void A_jpeg_drawn_through_the_surface_keeps_its_bytes()
    {
        byte[] jpeg = File.ReadAllBytes(Fixtures.Jpeg("exif-orientation-1.jpg"));
        var document = new PdfDocument();
        document.AddPage().Drawing.DrawImage(PdfImage.FromBytes(jpeg), 0, 0, 100, 100);

        byte[] file = PdfPageReader.SaveBytes(document);
        Assert.True(file.AsSpan().IndexOf(jpeg) >= 0);
    }

    [Theory]
    [InlineData(double.NaN, 0, 10, 10, 1, "x")]
    [InlineData(0, double.PositiveInfinity, 10, 10, 1, "y")]
    [InlineData(0, 0, 0, 10, 1, "width")]
    [InlineData(0, 0, 10, -1, 1, "height")]
    [InlineData(0, 0, 10, 10, 1.5, "opacity")]
    public void Invalid_picture_placement_is_refused_and_draws_nothing(double x, double y, double width, double height, double opacity, string paramName)
    {
        var document = new PdfDocument { CompressStreams = false };
        var page = document.AddPage();
        var image = PdfImage.FromPixels(Solid(1, 1, 0, 0, 0, 255), 1, 1);

        var error = Assert.Throws<ArgumentOutOfRangeException>(() => page.Drawing.DrawImage(image, x, y, width, height, opacity));

        Assert.Equal(paramName, error.ParamName);
        Assert.DoesNotContain("Do", PdfPageReader.Save(document)[0].Content);
    }

    [Fact]
    public void A_null_picture_is_refused()
    {
        var document = new PdfDocument();

        Assert.Throws<ArgumentNullException>(() => document.AddPage().Drawing.DrawImage(null!, 0, 0, 1, 1));
    }

    #endregion

    #region Private Methods

    private static byte[] Solid(int width, int height, byte r, byte g, byte b, byte a)
    {
        var pixels = new byte[width * height * 4];
        for (int i = 0; i < pixels.Length; i += 4)
        {
            pixels[i] = r;
            pixels[i + 1] = g;
            pixels[i + 2] = b;
            pixels[i + 3] = a;
        }
        return pixels;
    }

    private static string Text(PdfDocument document) => Encoding.Latin1.GetString(PdfPageReader.SaveBytes(document)).Replace("\r\n", "\n");

    #endregion

    #endregion
}
