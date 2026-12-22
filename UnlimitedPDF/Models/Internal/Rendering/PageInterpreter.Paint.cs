using UnlimitedPDF.Models.Internal.Reading;

namespace UnlimitedPDF.Models.Internal.Rendering;

/// <summary>
/// Transparency, shadings, and patterns (D-016): the graphics state operator (<c>gs</c>) with opacity and soft masks,
/// the shading operator (<c>sh</c>), and pattern colours (<c>cs</c>, <c>scn</c>) with tiling and shading patterns.
/// They become SVG opacity, gradients, patterns, and masks. What can't be shown as the PDF paints it stops the page,
/// as for any other content the preview doesn't draw.
/// </summary>
internal sealed partial class PageInterpreter
{
    #region Fields and Constants

    // Samples taken from a function that is not linear, per span between its bounds.
    private const int CurveSamples = 8;

    // Graphics state entries that change nothing a screen preview shows: overprint, smoothness, flatness, halftones,
    // and the black generation and undercolour removal used when printing in CMYK.
    private static readonly HashSet<string> IgnoredStateEntries = new(StringComparer.Ordinal)
    {
        "Type", "SA", "SM", "FL", "RI", "OP", "op", "OPM", "TK", "HT", "BG", "BG2", "UCR", "UCR2",
    };

    // How many cells a viewer draws for one tile of each drawn cell, counting the cells its own pattern paints draw:
    // shared definitions keep the drawing small while nested patterns multiply the viewer's work (A06).
    private readonly Dictionary<string, long> _cellCosts = new(StringComparer.Ordinal);

    private readonly Dictionary<PdfReadDictionary, RenderGradient> _gradients = new(ReferenceEqualityComparer.Instance);

    // Tiling pattern cells already drawn into the definitions, by pattern stream.
    private readonly Dictionary<PdfReadStream, string> _patternCells = new(ReferenceEqualityComparer.Instance);

    // Gradients already defined for shading patterns, by gradient and transformation, so repeated paints share one.
    private readonly Dictionary<(RenderGradient Gradient, string Transform), string> _patternGradientIds = new();

    // Tiling patterns already defined, by cell, tile, and transformation, so repeated paints share one.
    private readonly Dictionary<(string CellId, (double X, double Y, double Width, double Height) Tile, string Transform), string> _patternIds = new();

    // Gradients already defined for the shading operator, by shading dictionary: there the element carries the
    // transformation, so one definition serves every use.
    private readonly Dictionary<PdfReadDictionary, string> _shadingIds = new(ReferenceEqualityComparer.Instance);

    // The cells the viewer draws for the current output: the page so far, or the cell being drawn.
    private long _patternCost;

    private int _patternDepth;

    // The area the current output can show, in its own coordinates: the page, or a pattern cell's box.
    private (double X0, double Y0, double X1, double Y1) _region;

    private int _softMaskDepth;

    #endregion

    #region Methods

    #region Private Methods

    private void AppendGradient(RenderGradient gradient, string id, RenderMatrix? transform)
    {
        if (gradient.Radial)
        {
            var (x0, y0, r0, x1, y1, r1) = (gradient.Coords[0], gradient.Coords[1], gradient.Coords[2], gradient.Coords[3], gradient.Coords[4], gradient.Coords[5]);
            _defs.Append("<radialGradient id=\"").Append(id).Append("\" gradientUnits=\"userSpaceOnUse\" cx=\"").Append(SvgText.Number(x1))
                .Append("\" cy=\"").Append(SvgText.Number(y1)).Append("\" r=\"").Append(SvgText.Number(r1)).Append("\" fx=\"").Append(SvgText.Number(x0))
                .Append("\" fy=\"").Append(SvgText.Number(y0)).Append("\" fr=\"").Append(SvgText.Number(r0)).Append('"');
        }
        else
        {
            _defs.Append("<linearGradient id=\"").Append(id).Append("\" gradientUnits=\"userSpaceOnUse\" x1=\"").Append(SvgText.Number(gradient.Coords[0]))
                .Append("\" y1=\"").Append(SvgText.Number(gradient.Coords[1])).Append("\" x2=\"").Append(SvgText.Number(gradient.Coords[2]))
                .Append("\" y2=\"").Append(SvgText.Number(gradient.Coords[3])).Append('"');
        }
        if (transform is { } t)
        {
            _defs.Append(" gradientTransform=\"");
            SvgText.AppendMatrix(_defs, t);
            _defs.Append('"');
        }
        _defs.Append('>');
        foreach (var (offset, color) in gradient.Stops)
        {
            _defs.Append("<stop offset=\"").Append(SvgText.Number(offset)).Append("\" stop-color=\"");
            SvgText.AppendColor(_defs, color.Red, color.Green, color.Blue);
            _defs.Append("\"/>");
        }
        _defs.Append(gradient.Radial ? "</radialGradient>" : "</linearGradient>");
        CheckOutput();
    }

    private static void AppendOpacity(StringBuilder builder, string attribute, double opacity)
    {
        if (opacity < 1) builder.Append(' ').Append(attribute).Append("=\"").Append(SvgText.Number(opacity)).Append('"');
    }

    // Writes a fill or stroke paint: a colour, or a pattern; and its opacity below 1.
    private void AppendPaint(StringBuilder builder, bool fill)
    {
        var pattern = fill ? _state.FillPattern : _state.StrokePattern;
        builder.Append(fill ? " fill=\"" : " stroke=\"");
        if (pattern is not null)
        {
            string? id = PatternPaintServer(pattern);
            if (id is null) builder.Append("none\"");
            else builder.Append("url(#").Append(id).Append(")\"");
        }
        else
        {
            var c = fill ? _state.Fill : _state.Stroke;
            SvgText.AppendColor(builder, c.Red, c.Green, c.Blue);
            builder.Append('"');
        }
        AppendOpacity(builder, fill ? "fill-opacity" : "stroke-opacity", fill ? _state.FillOpacity : _state.StrokeOpacity);
    }

    private void AppendRegion(StringBuilder builder) =>
        builder.Append(" x=\"").Append(SvgText.Number(_region.X0)).Append("\" y=\"").Append(SvgText.Number(_region.Y0))
            .Append("\" width=\"").Append(SvgText.Number(_region.X1 - _region.X0)).Append("\" height=\"").Append(SvgText.Number(_region.Y1 - _region.Y0)).Append('"');

    // The box around a region's corners mapped by a transformation.
    private static (double X0, double Y0, double X1, double Y1) Bounds((double X0, double Y0, double X1, double Y1) region, RenderMatrix m)
    {
        var xs = new double[4];
        var ys = new double[4];
        int i = 0;
        foreach (var (x, y) in new[] { (region.X0, region.Y0), (region.X1, region.Y0), (region.X1, region.Y1), (region.X0, region.Y1) })
        {
            xs[i] = m.A * x + m.C * y + m.E;
            ys[i++] = m.B * x + m.D * y + m.F;
        }
        return (xs.Min(), ys.Min(), xs.Max(), ys.Max());
    }

    private string ColorSpace(IReadOnlyList<PdfReadValue> operands, PdfReadDictionary? resources)
    {
        if (operands.Count < 1 || operands[^1] is not PdfReadName name) throw new PageRenderException("A colour space is named wrongly.");
        if (name.Value is "DeviceRGB" or "DeviceGray" or "DeviceCMYK" or "Pattern") return name.Value;
        var spaces = _objects.Resolve(resources?["ColorSpace"]) as PdfReadDictionary;
        var space = _objects.Resolve(spaces?[name.Value]);
        return space switch
        {
            PdfReadNull => throw new PageRenderException($"The page uses a colour space it doesn't have ({Shorten(name.Value)})."),
            PdfReadName { Value: "DeviceRGB" or "DeviceGray" or "DeviceCMYK" or "Pattern" } device => device.Value,
            PdfReadArray { Count: 1 } array when _objects.Resolve(array.Items[0]) is PdfReadName { Value: "Pattern" } => "Pattern",
            _ => throw new PageRenderException("The page uses a colour space this preview doesn't draw."),
        };
    }

    // Draws a tiling pattern's cell once into the definitions, in pattern space and clipped to its box.
    private string DrawCell(PdfReadStream cell, (double X0, double Y0, double X1, double Y1) box)
    {
        if (_patternDepth >= _limits.MaxPatternDepth) throw new PageRenderException("The page nests patterns too deeply.");
        if (_saved.Count >= _limits.MaxStateDepth) throw new PageRenderException("The page nests saved states too deeply.");
        if (_inText) throw new PageRenderException("The page sets a tiling pattern inside a text object, which this preview doesn't draw.");

        int start = _body.Length;
        var outerRegion = _region;
        var outerResources = _currentResources;
        _saved.Push(_state);
        _state = new RenderState { Ctm = RenderMatrix.Identity, BaseSpace = RenderMatrix.Identity };
        _region = box;
        _patternDepth++;
        long outerCost = _patternCost;
        _patternCost = 1;
        long cost;
        try
        {
            AddSegment("M", box.X0, box.Y0);
            AddSegment("L", box.X1, box.Y0);
            AddSegment("L", box.X1, box.Y1);
            AddSegment("L", box.X0, box.Y1);
            AddSegment("Z");
            _pendingClip = "W";
            Paint(false, false, false);
            var resources = _objects.Resolve(cell.Dictionary["Resources"]) as PdfReadDictionary;
            Run(Decode(cell), resources);
            CloseGroups(_state);
        }
        finally
        {
            cost = _patternCost;
            _patternCost = outerCost;
            _patternDepth--;
            _region = outerRegion;
            _currentResources = outerResources;
            _state = _saved.Pop();
        }

        string content = _body.ToString(start, _body.Length - start);
        _body.Length = start;
        string id = NewId("t");
        _defs.Append("<g id=\"").Append(id).Append("\">").Append(content).Append("</g>");
        _cellCosts[id] = cost;
        CheckOutput();
        return id;
    }

    private static double Finite(PdfReadValue? value) => value is PdfReadNumber number && double.IsFinite(number.Value)
        ? number.Value
        : throw new PageRenderException("A graphics state has a value that is not a number.");

    private double[] FiniteArray(PdfReadValue? value, int count, string reason) => RenderValues.FiniteArray(value, _objects.Resolve, count, reason);

    // Reads an axial (2) or radial (3) shading: its geometry, extension, and colours as stops sampled from its
    // function, at most MaxShadingStops of them.
    private RenderGradient Gradient(PdfReadDictionary shading)
    {
        if (_gradients.TryGetValue(shading, out var known)) return known;

        int type = (int)((_objects.Resolve(shading["ShadingType"]) as PdfReadNumber)?.Value ?? 0);
        if (type is not (2 or 3)) throw new PageRenderException("The page uses a kind of shading this preview doesn't draw.");
        int components = _objects.Resolve(shading["ColorSpace"]) switch
        {
            PdfReadName { Value: "DeviceRGB" } => 3,
            PdfReadName { Value: "DeviceGray" } => 1,
            PdfReadName { Value: "DeviceCMYK" } => 4,
            _ => throw new PageRenderException("The page uses a shading in a colour space this preview doesn't draw."),
        };
        var coords = FiniteArray(shading["Coords"], type == 2 ? 4 : 6, "A shading's coordinates are not valid.");
        var domain = shading.ContainsKey("Domain") ? FiniteArray(shading["Domain"], 2, "A shading's domain is not valid.") : new double[] { 0, 1 };
        if (!(domain[1] > domain[0])) throw new PageRenderException("A shading's domain is not valid.");
        bool extendStart = false, extendEnd = false;
        if (_objects.Resolve(shading["Extend"]) is PdfReadArray { Count: 2 } extend)
        {
            extendStart = _objects.Resolve(extend.Items[0]) is PdfReadBoolean { Value: true };
            extendEnd = _objects.Resolve(extend.Items[1]) is PdfReadBoolean { Value: true };
        }
        if (type == 3 && (coords[2] < 0 || coords[5] < 0)) throw new PageRenderException("A shading's coordinates are not valid.");

        var function = ShadingFunction.Read(_objects.Resolve(shading["Function"]), _objects.Resolve, components);
        var stops = new List<(double Offset, (double Red, double Green, double Blue) Color)>();
        var breaks = function.Breaks.Where(b => b > domain[0] && b < domain[1]).Prepend(domain[0]).Append(domain[1]).ToList();
        for (int i = 0; i + 1 < breaks.Count; i++)
        {
            int samples = function.IsLinear ? 1 : CurveSamples;
            for (int s = 0; s <= samples; s++)
            {
                double x = breaks[i] + (breaks[i + 1] - breaks[i]) * s / samples;
                var c = function.Evaluate(x, fromAbove: s < samples);
                var color = RenderValues.ColorOf(c);
                stops.Add(((x - domain[0]) / (domain[1] - domain[0]), color));
                if (stops.Count > _limits.MaxShadingStops) throw new PageRenderException("The page has a shading with too many colours.");
            }
        }

        var gradient = RenderGradient.Create(type == 3, coords, extendStart, extendEnd, stops);
        _gradients[shading] = gradient;
        return gradient;
    }

    private RenderMatrix MatrixEntry(PdfReadDictionary dictionary, string key, string reason)
    {
        if (!dictionary.ContainsKey(key)) return RenderMatrix.Identity;
        var m = FiniteArray(dictionary[key], 6, reason);
        return new RenderMatrix(m[0], m[1], m[2], m[3], m[4], m[5]);
    }

    private static double Opacity(PdfReadValue? value) => Math.Clamp(Finite(value), 0, 1);

    // sh: paints the shading over the whole clipping area; areas the shading does not extend to stay unpainted.
    private void PaintShading(IReadOnlyList<PdfReadValue> operands, PdfReadDictionary? resources)
    {
        if (_inText) throw new PageRenderException("The page paints a shading inside a text object, which PDF doesn't allow.");
        if (operands.Count < 1 || operands[^1] is not PdfReadName name) throw new PageRenderException("A shading is named wrongly.");
        var shadings = _objects.Resolve(resources?["Shading"]) as PdfReadDictionary;
        if (_objects.Resolve(shadings?[name.Value]) is not PdfReadDictionary shading)
            throw new PageRenderException($"The page uses a shading it doesn't have ({Shorten(name.Value)}).");
        if (shading.ContainsKey("BBox")) throw new PageRenderException("The page uses a shading with a bounding box, which this preview doesn't draw.");

        var gradient = Gradient(shading);
        if (_state.Ctm.Inverse() is not { } inverse || gradient.IsEmpty) return; // nothing to see
        string region = gradient.Region(Bounds(_region, inverse), out bool evenOdd);
        if (!_shadingIds.TryGetValue(shading, out string? id))
        {
            id = NewId("g");
            AppendGradient(gradient, id, null);
            _shadingIds[shading] = id;
        }

        _paths++;
        _body.Append("<path d=\"").Append(region).Append("\" transform=\"");
        SvgText.AppendMatrix(_body, _state.Ctm);
        _body.Append("\" fill=\"url(#").Append(id).Append(")\"");
        if (evenOdd) _body.Append(" fill-rule=\"evenodd\"");
        AppendOpacity(_body, "fill-opacity", _state.FillOpacity);
        _body.Append("/>");
        CheckOutput();
    }

    private RenderPattern Pattern(PdfReadName name, PdfReadDictionary? resources)
    {
        var patterns = _objects.Resolve(resources?["Pattern"]) as PdfReadDictionary;
        var value = _objects.Resolve(patterns?[name.Value]);
        var dictionary = value switch
        {
            PdfReadStream stream => stream.Dictionary,
            PdfReadDictionary d => d,
            _ => throw new PageRenderException($"The page uses a pattern it doesn't have ({Shorten(name.Value)})."),
        };

        var matrix = MatrixEntry(dictionary, "Matrix", "A pattern's matrix is not valid.");
        // The pattern matrix maps pattern space to the default space of the content that uses it.
        var toOutput = matrix.Then(_state.BaseSpace);
        int type = (int)((_objects.Resolve(dictionary["PatternType"]) as PdfReadNumber)?.Value ?? 0);
        if (type == 2)
        {
            if (dictionary.ContainsKey("ExtGState")) throw new PageRenderException("The page uses a shading pattern with a graphics state, which this preview doesn't draw.");
            if (_objects.Resolve(dictionary["Shading"]) is not PdfReadDictionary shading) throw new PageRenderException("A shading pattern on the page has no shading.");
            if (shading.ContainsKey("BBox") || shading.ContainsKey("Background"))
                throw new PageRenderException("The page uses a shading pattern with a bounding box or background, which this preview doesn't draw.");
            var gradient = Gradient(shading);
            if (!gradient.ExtendStart || !gradient.ExtendEnd)
                throw new PageRenderException("The page fills with a shading that isn't extended, which this preview doesn't draw.");
            return new RenderPattern(toOutput, null, default, gradient);
        }
        if (type != 1 || value is not PdfReadStream cell) throw new PageRenderException("The page uses a kind of pattern this preview doesn't draw.");
        if ((_objects.Resolve(dictionary["PaintType"]) as PdfReadNumber)?.Value != 1)
            throw new PageRenderException("The page uses an uncoloured pattern, which this preview doesn't draw.");

        var box = Box(dictionary["BBox"]) ?? throw new PageRenderException("A tiling pattern on the page has no bounding box.");
        double xStep = Math.Abs(Finite(_objects.Resolve(dictionary["XStep"])));
        double yStep = Math.Abs(Finite(_objects.Resolve(dictionary["YStep"])));
        if (xStep <= 0 || yStep <= 0) throw new PageRenderException("A tiling pattern on the page has no step.");
        if (box.X1 - box.X0 > xStep || box.Y1 - box.Y0 > yStep)
            throw new PageRenderException("The page uses a tiling pattern whose cells overlap, which this preview doesn't draw.");

        if (!_patternCells.TryGetValue(cell, out string? id))
        {
            id = DrawCell(cell, box);
            _patternCells[cell] = id;
        }
        return new RenderPattern(toOutput, id, (box.X0, box.Y0, xStep, yStep), null);
    }

    // The paint server for a pattern used where the transformation is the current one: an SVG pattern or gradient
    // whose transform maps pattern space to the user space of the painted element. Null when that space is flat.
    private string? PatternPaintServer(RenderPattern pattern)
    {
        if (_state.Ctm.Inverse() is not { } inverse) return null;
        var transform = pattern.ToOutput.Then(inverse);
        if (!transform.IsFinite()) throw new PageRenderException("The page has a transformation that is not finite.");
        if (pattern.Gradient is { } gradient)
        {
            if (gradient.IsEmpty) return null;
            var matrix = new StringBuilder();
            SvgText.AppendMatrix(matrix, transform);
            var key = (gradient, matrix.ToString());
            if (!_patternGradientIds.TryGetValue(key, out string? gradientId))
            {
                gradientId = NewId("g");
                AppendGradient(gradient, gradientId, transform);
                _patternGradientIds[key] = gradientId;
            }
            return gradientId;
        }

        // Every paint is charged, as a viewer draws the cells again for each; the definition is shared (review R-C05).
        _patternCost = Math.Min(_patternCost + _cellCosts[pattern.CellId!], long.MaxValue / 2);
        if (_patternCost > _limits.MaxPatternCells) throw new PageRenderException("The page's patterns repeat inside each other too often to draw.");
        var transformText = new StringBuilder();
        SvgText.AppendMatrix(transformText, transform);
        var definition = (pattern.CellId!, pattern.Tile, transformText.ToString());
        if (_patternIds.TryGetValue(definition, out string? known)) return known;
        string id = NewId("p");
        _patternIds[definition] = id;
        _defs.Append("<pattern id=\"").Append(id).Append("\" patternUnits=\"userSpaceOnUse\" x=\"").Append(SvgText.Number(pattern.Tile.X))
            .Append("\" y=\"").Append(SvgText.Number(pattern.Tile.Y)).Append("\" width=\"").Append(SvgText.Number(pattern.Tile.Width))
            .Append("\" height=\"").Append(SvgText.Number(pattern.Tile.Height)).Append("\" patternTransform=\"").Append(definition.Item3);
        // Without a view box, a pattern's content starts at the tile's corner, so the cell moves back by that corner.
        _defs.Append("\"><use href=\"#").Append(pattern.CellId).Append('"');
        if (pattern.Tile.X != 0 || pattern.Tile.Y != 0)
            _defs.Append(" transform=\"translate(").Append(SvgText.Number(-pattern.Tile.X)).Append(' ').Append(SvgText.Number(-pattern.Tile.Y)).Append(")\"");
        _defs.Append("/></pattern>");
        CheckOutput();
        return id;
    }

    private static string RectanglePath((double X0, double Y0, double X1, double Y1) r) =>
        $"M{SvgText.Number(r.X0)} {SvgText.Number(r.Y0)}L{SvgText.Number(r.X1)} {SvgText.Number(r.Y0)}L{SvgText.Number(r.X1)} {SvgText.Number(r.Y1)}L{SvgText.Number(r.X0)} {SvgText.Number(r.Y1)}Z";

    private void RequireColorForText()
    {
        if (_state.FillPattern is not null || _state.StrokePattern is not null)
            throw new PageRenderException("The page draws text with a pattern, which this preview doesn't draw.");
    }

    // Runs a transparency, shading, or pattern operator; false when the operator is not one of them.
    private bool RunPaint(string op, IReadOnlyList<PdfReadValue> operands, PdfReadDictionary? resources)
    {
        switch (op)
        {
            case "gs": SetGraphicsState(operands, resources); return true;
            case "sh": PaintShading(operands, resources); return true;
            case "cs": _state.FillSpace = ColorSpace(operands, resources); _state.Fill = (0, 0, 0); _state.FillPattern = null; return true;
            case "CS": _state.StrokeSpace = ColorSpace(operands, resources); _state.Stroke = (0, 0, 0); _state.StrokePattern = null; return true;
            case "sc": case "scn": SetColor(true, operands, resources, op == "scn"); return true;
            case "SC": case "SCN": SetColor(false, operands, resources, op == "SCN"); return true;
            default: return false;
        }
    }

    private void SetColor(bool fill, IReadOnlyList<PdfReadValue> operands, PdfReadDictionary? resources, bool allowPattern)
    {
        string space = fill ? _state.FillSpace : _state.StrokeSpace;
        if (space == "Pattern")
        {
            if (!allowPattern || operands.Count < 1 || operands[^1] is not PdfReadName name) throw new PageRenderException("A pattern colour is set wrongly.");
            if (operands.Count > 1) throw new PageRenderException("The page uses an uncoloured pattern, which this preview doesn't draw.");
            var paint = Pattern(name, resources);
            if (fill) _state.FillPattern = paint; else _state.StrokePattern = paint;
            return;
        }

        var c = Numbers(operands, space switch { "DeviceRGB" => 3, "DeviceCMYK" => 4, _ => 1 });
        var color = RenderValues.ColorOf(c);
        if (fill) _state.Fill = color; else _state.Stroke = color;
    }

    private void SetGraphicsState(IReadOnlyList<PdfReadValue> operands, PdfReadDictionary? resources)
    {
        if (operands.Count < 1 || operands[^1] is not PdfReadName name) throw new PageRenderException("A graphics state is named wrongly.");
        var states = _objects.Resolve(resources?["ExtGState"]) as PdfReadDictionary;
        if (_objects.Resolve(states?[name.Value]) is not PdfReadDictionary state)
            throw new PageRenderException($"The page uses a graphics state it doesn't have ({Shorten(name.Value)}).");

        foreach (string key in state.Keys)
        {
            var value = _objects.Resolve(state[key]);
            switch (key)
            {
                case "ca": _state.FillOpacity = Opacity(value); break;
                case "CA": _state.StrokeOpacity = Opacity(value); break;
                case "LW": _state.LineWidth = Finite(value); break;
                case "LC": _state.LineCap = (int)Finite(value); break;
                case "LJ": _state.LineJoin = (int)Finite(value); break;
                case "ML": _state.MiterLimit = Finite(value); break;
                case "D":
                    if (value is not PdfReadArray { Count: 2 } d || _objects.Resolve(d.Items[0]) is not PdfReadArray { Count: <= MaxDashEntries } dash)
                        throw new PageRenderException("A dash pattern is not valid.");
                    _state.Dash = dash.Items.Select(item => Math.Abs(Finite(_objects.Resolve(item)))).ToArray();
                    _state.DashPhase = Finite(_objects.Resolve(d.Items[1]));
                    break;
                case "BM":
                    var mode = value is PdfReadArray { Count: > 0 } modes ? _objects.Resolve(modes.Items[0]) : value;
                    if (mode is not PdfReadName { Value: "Normal" or "Compatible" })
                        throw new PageRenderException("The page uses a blend mode, which this preview doesn't draw.");
                    break;
                case "AIS":
                    if (value is PdfReadBoolean { Value: true }) throw new PageRenderException("The page uses alpha as shape, which this preview doesn't draw.");
                    break;
                case "TR": case "TR2":
                    if (value is not PdfReadName { Value: "Identity" or "Default" }) throw new PageRenderException("The page uses a transfer function, which this preview doesn't draw.");
                    break;
                case "SMask": SetSoftMask(value); break;
                default:
                    if (!IgnoredStateEntries.Contains(key))
                        throw new PageRenderException($"The page uses the graphics state entry {Shorten(key)}, which this preview doesn't draw.");
                    break;
            }
        }
    }

    // A soft mask covers what is painted until the state is restored: an SVG mask drawn from the mask's group, at the
    // transformation the graphics state is set with, and a group that uses it, closed by Q.
    private void SetSoftMask(PdfReadValue? value)
    {
        if (value is PdfReadName { Value: "None" })
        {
            if (_state.SoftMask) throw new PageRenderException("The page ends a soft mask before restoring the state, which this preview doesn't draw.");
            return;
        }
        if (value is not PdfReadDictionary mask || _objects.Resolve(mask["G"]) is not PdfReadStream group)
            throw new PageRenderException("A soft mask on the page is not valid.");
        string kind = (_objects.Resolve(mask["S"]) as PdfReadName)?.Value ?? string.Empty;
        if (kind is not ("Luminosity" or "Alpha")) throw new PageRenderException("A soft mask on the page is not valid.");
        if (mask.ContainsKey("TR") && _objects.Resolve(mask["TR"]) is not PdfReadName { Value: "Identity" })
            throw new PageRenderException("The page uses a soft mask transfer function, which this preview doesn't draw.");
        if (_softMaskDepth >= _limits.MaxSoftMaskDepth) throw new PageRenderException("The page nests soft masks too deeply.");
        if (_state.SoftMask) throw new PageRenderException("The page replaces a soft mask that is in force, which this preview doesn't draw.");

        // The group is drawn with the current transformation and no transparency of its own.
        int start = _body.Length;
        if (_saved.Count >= _limits.MaxStateDepth) throw new PageRenderException("The page nests saved states too deeply.");
        _saved.Push(_state);
        _state = _state.Copy();
        _state.OpenGroups = 0;
        _state.FillOpacity = _state.StrokeOpacity = 1;
        _state.SoftMask = false;
        if (kind == "Luminosity" && _objects.Resolve(mask["BC"]) is PdfReadArray backdrop && backdrop.Items.Any(item => _objects.Resolve(item) is PdfReadNumber { Value: not 0 }))
        {
            var c = backdrop.Items.Select(item => Finite(_objects.Resolve(item))).ToArray();
            var color = c.Length is 1 or 3 or 4 ? RenderValues.ColorOf(c) : throw new PageRenderException("A soft mask's backdrop is not valid.");
            _body.Append("<path d=\"").Append(RectanglePath(_region)).Append("\" fill=\"");
            SvgText.AppendColor(_body, color.Item1, color.Item2, color.Item3);
            _body.Append("\"/>");
        }
        _softMaskDepth++;
        try
        {
            DrawForm(group, isGroup: true);
        }
        finally
        {
            _softMaskDepth--;
        }
        CloseGroups(_state);
        _state = _saved.Pop();

        string content = _body.ToString(start, _body.Length - start);
        _body.Length = start;
        string id = NewId("m");
        _defs.Append("<mask id=\"").Append(id).Append("\" maskUnits=\"userSpaceOnUse\"");
        AppendRegion(_defs);
        if (kind == "Alpha") _defs.Append(" mask-type=\"alpha\"");
        _defs.Append('>').Append(content).Append("</mask>");
        _body.Append("<g mask=\"url(#").Append(id).Append(")\">");
        _state.OpenGroups++;
        _state.SoftMask = true;
        if (++_clipDepth > _limits.MaxClipDepth) throw new PageRenderException("The page nests clipping paths too deeply.");
        CheckOutput();
    }

    #endregion

    #endregion
}
