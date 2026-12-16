using System.Reflection;
using UnlimitedPDF.Models.Internal.Drawing;
using UnlimitedPDF.Tests.Support;

namespace UnlimitedPDF.Tests;

/// <summary>
/// A drawing call that fails leaves the surface and the document as they were (A08, A10; review SEC-05, SEC-06).
/// </summary>
public class DrawingFailureTests
{
    #region Methods

    #region Public Methods

    [Fact]
    public void A_transform_that_overflows_names_the_caller_parameter_and_keeps_the_current_one()
    {
        // Each value is one a PDF reader handles; combined with the transform in force they are not (D-020).
        var drawing = new PdfDocument().AddPage().Drawing;
        drawing.Scale(1e9, 1e9);
        var before = drawing.CurrentTransform;

        Assert.Equal("scaleX", Assert.Throws<ArgumentOutOfRangeException>(() => drawing.Scale(1e9, 1e9)).ParamName);
        Assert.Equal("matrix", Assert.Throws<ArgumentOutOfRangeException>(() => drawing.Transform(new PdfMatrix(1e9, 0, 0, 1e9, 0, 0))).ParamName);
        Assert.Equal("x", Assert.Throws<ArgumentOutOfRangeException>(() => drawing.Translate(double.MaxValue, 0)).ParamName);
        Assert.Equal("y", Assert.Throws<ArgumentOutOfRangeException>(() => drawing.Translate(0, 10)).ParamName);
        Assert.Equal(before, drawing.CurrentTransform);

        // On a top-left surface the pattern's placement moves by the cell height, which goes too far under the scale.
        var topLeft = new PdfDocument().AddPage().GetDrawing(PdfDrawingOrigin.TopLeft);
        topLeft.Scale(1e9, 1e9);
        var pattern = new PdfTilingPattern(1e9, 1e9, cell => cell.Fill(new PdfPath().AddRectangle(0, 0, 1, 1), PdfColor.Black));
        Assert.Equal("pattern", Assert.Throws<ArgumentOutOfRangeException>(() => topLeft.Fill(new PdfPath().AddRectangle(0, 0, 1, 1), pattern)).ParamName);
    }

    [Fact]
    public void A_clip_or_picture_box_that_overflows_is_refused_at_the_call_under_the_caller_parameter()
    {
        var document = new PdfDocument();
        var drawing = document.AddPage().Drawing;
        drawing.Scale(1e3, 1e3);
        Assert.Equal("path", Assert.Throws<ArgumentOutOfRangeException>(() => drawing.Clip(new PdfPath().AddRectangle(0, 0, 1e7, 1e7))).ParamName);

        var picture = PdfImage.FromFile(Fixtures.Jpeg("rgb-baseline.jpg"));
        var topLeft = document.AddPage().GetDrawing(PdfDrawingOrigin.TopLeft);
        Assert.Equal("y", Assert.Throws<ArgumentOutOfRangeException>(() => topLeft.DrawImage(picture, 0, 2e9, 10, 2e9)).ParamName);

        // Nothing refused stays in the page, so the document still saves.
        Assert.Empty(PdfStructureChecker.Check(PdfPageReader.SaveBytes(document)));
    }

    [Theory]
    [InlineData("exif-orientation-1.jpg")]
    [InlineData("exif-orientation-2.jpg")]
    [InlineData("exif-orientation-6.jpg")]
    public void A_picture_box_whose_far_corner_overflows_is_refused_under_the_parameter_that_moves_it(string file)
    {
        // Whatever the picture's orientation, x + width and y + height are checked, under x and y (review L2-01).
        var picture = PdfImage.FromFile(Fixtures.Jpeg(file));
        foreach (var origin in new[] { PdfDrawingOrigin.BottomLeft, PdfDrawingOrigin.TopLeft })
        {
            var drawing = new PdfDocument().AddPage().GetDrawing(origin);
            Assert.Equal("x", Assert.Throws<ArgumentOutOfRangeException>(() => drawing.DrawImage(picture, 2e9, 0, 2e9, 10)).ParamName);
            Assert.Equal("y", Assert.Throws<ArgumentOutOfRangeException>(() => drawing.DrawImage(picture, 0, 2e9, 10, 2e9)).ParamName);
        }
    }

    [Fact]
    public void A_rotation_or_pattern_placement_that_overflows_is_refused_under_the_caller_parameter()
    {
        // Finite values that multiply or add past what a number holds name the caller's parameter (review L4-02).
        var document = new PdfDocument();
        var drawing = document.AddPage().GetDrawing(PdfDrawingOrigin.TopLeft);
        Assert.Equal("centerX", Assert.Throws<ArgumentOutOfRangeException>(() => drawing.Rotate(180, 1e308, 1e308)).ParamName);
        Assert.Equal("centerX", Assert.Throws<ArgumentOutOfRangeException>(() => drawing.Rotate(180, 2e9, 0)).ParamName);
        Assert.Equal("centerX", Assert.Throws<ArgumentOutOfRangeException>(() => PdfMatrix.CreateRotation(180, 1e308, 1e308)).ParamName);
        Assert.Equal("centerY", Assert.Throws<ArgumentOutOfRangeException>(() => PdfMatrix.CreateRotation(180, 0, 1e308)).ParamName);

        var picture = PdfImage.FromFile(Fixtures.Jpeg("rgb-baseline.jpg"));
        var tiles = new PdfImagePattern(picture, 1, 2e9, 0, 2e9);
        Assert.Equal("pattern", Assert.Throws<ArgumentOutOfRangeException>(() => drawing.Fill(new PdfPath().AddRectangle(0, 0, 10, 10), tiles)).ParamName);

        // Nothing refused stays in the page, so the document still saves.
        Assert.Empty(PdfStructureChecker.Check(PdfPageReader.SaveBytes(document)));
    }

    [Fact]
    public void A_value_that_would_be_written_badly_is_refused_at_the_call_under_its_parameter()
    {
        // D-020 (review R-C03): a transform written with no area, stops written as one offset, and numbers past what a
        // PDF reader handles are refused where they are passed; nothing is drawn and the document still saves.
        var document = new PdfDocument();
        var drawing = document.AddPage().Drawing;
        var before = drawing.CurrentTransform;

        Assert.Equal("scaleX", Assert.Throws<ArgumentOutOfRangeException>(() => drawing.Scale(1e-7, 1e-7)).ParamName);
        Assert.Equal("scaleY", Assert.Throws<ArgumentOutOfRangeException>(() => drawing.Scale(1, 1e-7)).ParamName);
        Assert.Equal("scaleX", Assert.Throws<ArgumentOutOfRangeException>(() => drawing.Scale(0, 0)).ParamName);
        Assert.Equal("matrix", Assert.Throws<ArgumentOutOfRangeException>(() => drawing.Transform(default)).ParamName);
        Assert.Equal("matrix", Assert.Throws<ArgumentOutOfRangeException>(() => drawing.Transform(new PdfMatrix(1, 2, 2, 4, 0, 0))).ParamName);
        Assert.Equal("x", Assert.Throws<ArgumentOutOfRangeException>(() => drawing.Translate(3e9, 0)).ParamName);
        Assert.Equal("y", Assert.Throws<ArgumentOutOfRangeException>(() => drawing.Translate(0, -3e9)).ParamName);
        Assert.Equal(before, drawing.CurrentTransform);

        // Small scales that still write keep working, until together they write as 0.
        drawing.Scale(0.001, 0.001);
        drawing.Scale(0.001, 0.001);
        Assert.Equal("scaleX", Assert.Throws<ArgumentOutOfRangeException>(() => drawing.Scale(0.001, 0.001)).ParamName);

        Assert.Equal("x", Assert.Throws<ArgumentOutOfRangeException>(() => new PdfPath().MoveTo(3e9, 0)).ParamName);
        Assert.Equal("endY", Assert.Throws<ArgumentOutOfRangeException>(() => new PdfLinearGradient(0, 0, 0, 3e9, Stops(0, 1))).ParamName);
        Assert.Equal("value", Assert.Throws<ArgumentOutOfRangeException>(() => new PdfStrokeStyle { Width = 3e9 }).ParamName);
        Assert.Equal("width", Assert.Throws<ArgumentOutOfRangeException>(() => new PdfTilingPattern(1e-7, 4, cell => { })).ParamName);
        var picture = PdfImage.FromFile(Fixtures.Jpeg("rgb-baseline.jpg"));
        Assert.Equal("height", Assert.Throws<ArgumentOutOfRangeException>(() => drawing.DrawImage(picture, 0, 0, 10, 1e-7)).ParamName);

        Assert.Equal("stops", Assert.Throws<ArgumentException>(() => new PdfLinearGradient(0, 0, 10, 0, Stops(0, 0.5, 0.5000001, 1))).ParamName);
        // Equal offsets make a hard edge, which stays allowed.
        drawing.Fill(new PdfPath().AddRectangle(0, 0, 10, 10), new PdfLinearGradient(0, 0, 10, 0, Stops(0, 0.5, 0.5, 1)));

        Assert.Empty(PdfStructureChecker.Check(PdfPageReader.SaveBytes(document)));
    }

    [Fact]
    public void A_resource_that_fails_to_write_leaves_no_object_behind()
    {
        var document = new PdfDocument { CompressStreams = false };
        document.AddPage().AddText("Kept", 72, 72);
        var register = typeof(PdfDocument).GetMethod("RegisterDrawing", BindingFlags.Instance | BindingFlags.NonPublic)!;

        // The failing resource first registers one it refers to, then throws: neither may stay in the file.
        var error = Assert.Throws<TargetInvocationException>(() => register.Invoke(document, new object[] { new Failing() }));
        Assert.IsType<InvalidOperationException>(error.InnerException);

        byte[] pdf = PdfPageReader.SaveBytes(document);
        Assert.Empty(PdfStructureChecker.Check(pdf));
        Assert.DoesNotContain("/Inner true", System.Text.Encoding.Latin1.GetString(pdf));
        // The resource it referred to registers again from scratch, once.
        int inner = (int)register.Invoke(document, new object[] { new Inner() })!;
        Assert.Equal(inner, (int)register.Invoke(document, new object[] { new Inner() })!);
    }

    #endregion

    #region Private Methods

    // Black stops at the given offsets.
    private static PdfGradientStop[] Stops(params double[] offsets) =>
        offsets.Select(offset => new PdfGradientStop(offset, PdfColor.Black)).ToArray();

    #endregion

    #endregion

    #region Nested Types

    private sealed class Inner : DrawingResource
    {
        public override string? Category => null;
        public override string Key => "test:inner";
        public override string Prefix => "T";
        public override (string Dictionary, byte[]? Stream) Write(DrawingObjectWriter writer) => ("<< /Inner true >>", null);
    }

    private sealed class Failing : DrawingResource
    {
        public override string? Category => null;
        public override string Key => "test:failing";
        public override string Prefix => "T";

        public override (string Dictionary, byte[]? Stream) Write(DrawingObjectWriter writer)
        {
            writer.ObjectFor(new Inner());
            throw new InvalidOperationException("Failed on purpose.");
        }
    }

    #endregion
}
