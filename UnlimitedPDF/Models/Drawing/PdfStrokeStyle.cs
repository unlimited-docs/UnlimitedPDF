namespace UnlimitedPDF;

/// <summary>
/// How a page's drawing surface strokes a path: width, dash pattern, corners, and ends (WR-043). Values are checked
/// when they are set.
/// </summary>
public sealed class PdfStrokeStyle
{
    #region Fields and Constants

    private PdfLineCap _cap = PdfLineCap.Butt;
    private IReadOnlyList<double>? _dash;
    private double _dashPhase;
    private PdfLineJoin _join = PdfLineJoin.Miter;
    private double _miterLimit = 10;
    private double _width = 1;

    #endregion

    #region Constructors and Finalizers

    /// <summary>
    /// Initializes a solid style one point wide with miter corners and butt ends.
    /// </summary>
    [AddedVersion("1.3.0")]
    [Description("Initializes a solid style one point wide with miter corners and butt ends.")]
    public PdfStrokeStyle()
    {
    }

    #endregion

    #region Methods

    #region Internal Methods

    /// <summary>
    /// Returns a copy, so later changes to the style do not reach a draw call.
    /// </summary>
    /// <returns>The copy.</returns>
    internal PdfStrokeStyle Clone() => new()
    {
        _width = _width,
        _dash = _dash,
        _dashPhase = _dashPhase,
        _cap = _cap,
        _join = _join,
        _miterLimit = _miterLimit,
    };

    #endregion

    #endregion

    #region Properties, Indexers

    /// <summary>
    /// Gets or sets how open ends and dashes end (default <see cref="PdfLineCap.Butt"/>).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a defined cap.</exception>
    [AddedVersion("1.3.0")]
    [Description("Gets or sets how open ends and dashes end.")]
    public PdfLineCap Cap
    {
        get => _cap;
        set
        {
            if (!Enum.IsDefined(typeof(PdfLineCap), value)) throw new ArgumentOutOfRangeException(nameof(value), value, "The cap is not a defined value.");
            _cap = value;
        }
    }

    /// <summary>
    /// Gets or sets the dash pattern: lengths in points of dashes and gaps in turn (for example 6 on, 3 off), or null
    /// for a solid line. A zero length draws a dot with round or square caps. At least one length must be greater than
    /// zero.
    /// </summary>
    /// <exception cref="ArgumentException">The pattern is empty, or every length is zero.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A length is negative, not finite, or past 2,147,483,647.</exception>
    [AddedVersion("1.3.0")]
    [Description("Gets or sets the dash pattern as dash and gap lengths in points, or null for a solid line.")]
    public IReadOnlyList<double>? Dash
    {
        get => _dash;
        set
        {
            if (value is null)
            {
                _dash = null;
                return;
            }

            var copy = value.ToArray();
            if (copy.Length == 0) throw new ArgumentException("A dash pattern needs at least one length; use null for a solid line.", nameof(value));
            foreach (double length in copy)
            {
                Guard.NonNegative(length, nameof(value), "Each dash length must be a finite number of points, zero or greater.");
                DrawingNumber.Ensure(length, nameof(value));
            }
            if (copy.All(length => length == 0)) throw new ArgumentException("A dash pattern needs at least one length greater than zero.", nameof(value));
            _dash = Array.AsReadOnly(copy);
        }
    }

    /// <summary>
    /// Gets or sets how far into the dash pattern the stroke starts, in points (default 0).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative, not finite, or past 2,147,483,647.</exception>
    [AddedVersion("1.3.0")]
    [Description("Gets or sets how far into the dash pattern the stroke starts, in points.")]
    public double DashPhase
    {
        get => _dashPhase;
        set
        {
            Guard.NonNegative(value, nameof(value), "The dash phase must be a finite number of points, zero or greater.");
            DrawingNumber.Ensure(value, nameof(value));
            _dashPhase = value;
        }
    }

    /// <summary>
    /// Gets or sets how corners are joined (default <see cref="PdfLineJoin.Miter"/>).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a defined join.</exception>
    [AddedVersion("1.3.0")]
    [Description("Gets or sets how corners are joined.")]
    public PdfLineJoin Join
    {
        get => _join;
        set
        {
            if (!Enum.IsDefined(typeof(PdfLineJoin), value)) throw new ArgumentOutOfRangeException(nameof(value), value, "The join is not a defined value.");
            _join = value;
        }
    }

    /// <summary>
    /// Gets or sets the longest a miter corner may reach, as a multiple of the line width, before it is cut to a bevel
    /// (default 10).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is below 1, not finite, or past 2,147,483,647.</exception>
    [AddedVersion("1.3.0")]
    [Description("Gets or sets the longest a miter corner may reach, as a multiple of the line width.")]
    public double MiterLimit
    {
        get => _miterLimit;
        set
        {
            if (double.IsNaN(value) || double.IsInfinity(value) || value < 1)
                throw new ArgumentOutOfRangeException(nameof(value), value, "The miter limit must be a finite number, 1 or greater.");
            DrawingNumber.Ensure(value, nameof(value));
            _miterLimit = value;
        }
    }

    /// <summary>
    /// Gets or sets the line width, in points (default 1); 0 draws the thinnest line the device can show.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative, not finite, or past 2,147,483,647.</exception>
    [AddedVersion("1.3.0")]
    [Description("Gets or sets the line width, in points.")]
    public double Width
    {
        get => _width;
        set
        {
            Guard.NonNegative(value, nameof(value), "The line width must be a finite number of points, zero or greater.");
            DrawingNumber.Ensure(value, nameof(value));
            _width = value;
        }
    }

    #endregion
}
