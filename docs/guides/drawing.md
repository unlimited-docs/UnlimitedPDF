# Drawing

[README](../../README.md) · [All guides](README.md) · [Try it live](https://unlimitedpdf.dev/playground/create/drawing)

Available from UnlimitedPDF 1.3.0.

Draw vector graphics on a page of any size: paths filled and stroked in any colour and opacity, gradients, patterns, pictures cropped by a clip, transforms, and runs of glyphs that a layout engine has already placed. Every page has a drawing surface. `page.Drawing` measures from the bottom-left corner with y going up, as the `Add*` methods do; `page.GetDrawing(PdfDrawingOrigin.TopLeft)` measures from the top-left corner with y going down.

```cs
using UnlimitedPDF;

var document = new PdfDocument
{
    Title = "Spring poster",
    Author = "Design team",
    Language = "en-US",
};

// A page of an exact size, in points (1/72 inch), measured from its top-left corner.
var page = document.AddPage(440, 340);
var drawing = page.GetDrawing(PdfDrawingOrigin.TopLeft);

// A banner filled with a gradient from orange to purple.
var orange = PdfColor.FromRgb(255, 122, 0);
var purple = PdfColor.FromRgb(106, 0, 168);
drawing.Fill(new PdfPath().AddRectangle(24, 24, 392, 72), new PdfLinearGradient(24, 0, 416, 0, new[]
{
    new PdfGradientStop(0, orange),
    new PdfGradientStop(1, purple),
}));

// A word as a glyph run: the glyph IDs and advances a layout engine chose for "Drawn" in this
// NotoSans-Regular.ttf file; other fonts number their glyphs differently.
var font = PdfFont.FromFile("NotoSans-Regular.ttf");
double[] advances = new double[] { 730, 413, 561, 786, 618 }.Select(units => units * 40 / 1000).ToArray();
var run = new PdfGlyphRun(new[] { 39, 85, 68, 90, 81 }, advances, "Drawn", new[] { 0, 1, 2, 3, 4 });
drawing.DrawGlyphs(font, 40, run, 44, 74, PdfColor.White);

// A photo cropped to a circle: the clip lasts until the matching Restore.
drawing.Save();
drawing.Clip(new PdfPath().AddEllipse(24, 116, 140, 140));
drawing.DrawImage(PdfImage.FromFile("photo.jpg"), 24, 116, 186, 140);
drawing.Restore();

// Two circles at 70% opacity, so the overlap shows both colours.
drawing.Fill(new PdfPath().AddEllipse(230, 116, 110, 110), orange, opacity: 0.7);
drawing.Fill(new PdfPath().AddEllipse(290, 146, 110, 110), purple, opacity: 0.7);

// A square turned 45 degrees around its centre; Restore ends the turn.
drawing.Save();
drawing.Rotate(45, 380, 60);
drawing.Fill(new PdfPath().AddRectangle(366, 46, 28, 28), PdfColor.White, opacity: 0.8);
drawing.Restore();

// A dashed curve with round ends.
var dashed = new PdfStrokeStyle { Width = 2, Cap = PdfLineCap.Round, Dash = new[] { 6.0, 4.0 } };
drawing.Stroke(new PdfPath().MoveTo(230, 282).CurveTo(280, 250, 350, 300, 410, 266), PdfColor.Black, dashed);

// A strip filled with a hatch: the cell is drawn once and repeated.
var gray = PdfColor.FromRgb(90, 90, 90);
var hatch = new PdfTilingPattern(10, 10, cell => cell.Stroke(new PdfPath().MoveTo(0, 10).LineTo(10, 0), gray));
drawing.Fill(new PdfPath().AddRectangle(24, 292, 392, 24), hatch);

document.Save("drawing.pdf");
```

![drawing.pdf: a gradient banner with the word Drawn and a turned white square, a photo cropped to a circle, two overlapping see-through circles, a dashed curve, and a hatched strip](https://raw.githubusercontent.com/unlimited-docs/UnlimitedPDF/main/assets/derived/readme/drawing.jpg)

- `AddPage(width, height)` adds a page of an exact size in points, from 3 to 14,400, whatever `PageSize` is. It is an ordinary page: headers, footers, margins, and the body flow apply at its size, and the pages a table or the flow continues onto keep that size.
- Drawing calls are drawn in the order they are made, together with the page's `Add*` content, which the surface's transforms and clips never change. A call with a value it can't draw, such as an opacity outside 0 to 1, a size of zero, or a number that isn't finite, throws and draws nothing.
- `Translate`, `Scale`, `Rotate`, and `Transform` with a `PdfMatrix` move, size, and turn what is drawn after them. `Clip` limits later drawing to the inside of a path. `Save` and `Restore` keep both on a stack up to 28 deep, and `Restore` without a matching `Save` throws.
- A `PdfPath` is built from `MoveTo`, `LineTo`, `CurveTo` (a cubic Bézier curve), `Close`, `AddRectangle`, and `AddEllipse`. With `PdfFillRule.EvenOdd`, a shape drawn inside another one cuts a hole. `PdfStrokeStyle` sets the width, dashes, ends (`PdfLineCap`), corners (`PdfLineJoin`), and miter limit.
- `PdfLinearGradient` and `PdfRadialGradient` take 2 to 10 stops in ascending order, each with an offset from 0 to 1, a colour, and an opacity; a stop below opacity 1 fades the fill. The end colours continue past the ends unless `ExtendStart` or `ExtendEnd` is set to false.
- `PdfTilingPattern` repeats a cell that you draw on its own surface, measured from the cell's bottom-left corner; glyph runs can't be drawn in a cell. A cell may fill with another pattern, up to 8 patterns deep in all. `PdfImagePattern` repeats a picture at the size and offset you give. Each pattern is drawn once and stored once in the file for each transform it is used under, however often it is used.
- `DrawImage` draws any `PdfImage` upright in a box, on either origin: JPEG, PNG, or raw pixels from `PdfImage.FromPixels`, which takes four bytes per pixel (red, green, blue, and alpha) from the top-left corner. A picture is stored once in the file, however often it is drawn.
- `DrawGlyphs` draws the glyphs a layout engine has chosen, at its advances and offsets in points, in one colour, with any font loaded with `PdfFont`. The file embeds only the glyphs used, and copy and search return the run's text. A glyph ID that isn't in the font throws.
- `Title`, `Author`, `Subject`, `Keywords`, `Creator`, `CreationDate`, `ModificationDate`, and `Language` set the file's properties; viewers show the title in place of the file name. `Language` takes a language tag such as `en-US`, `hi`, or `ar-EG` and throws `ArgumentException` for anything else. In a document that adds pages from an existing PDF, each property you set replaces that file's value, and the file's XMP metadata is left out so the two can't disagree.
