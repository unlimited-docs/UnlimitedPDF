namespace UnlimitedPDF;

/// <summary>
/// An affine transform of the drawing surface, as the six numbers <c>a b c d e f</c> of a PDF matrix: a point
/// (x, y) moves to (a·x + c·y + e, b·x + d·y + f). Lengths are in points (WR-023).
/// </summary>
public readonly struct PdfMatrix : IEquatable<PdfMatrix>
{
    #region Fields and Constants

    private const string FiniteMessage = "The value must be a finite number.";

    #endregion

    #region Constructors and Finalizers

    /// <summary>
    /// Initializes a matrix from its six numbers.
    /// </summary>
    /// <param name="a">The horizontal scale and rotation part.</param>
    /// <param name="b">The vertical skew and rotation part.</param>
    /// <param name="c">The horizontal skew and rotation part.</param>
    /// <param name="d">The vertical scale and rotation part.</param>
    /// <param name="e">The horizontal move, in points.</param>
    /// <param name="f">The vertical move, in points.</param>
    /// <exception cref="ArgumentOutOfRangeException">A number is not finite.</exception>
    [AddedVersion("1.3.0")]
    [Description("Initializes a matrix from its six numbers.")]
    public PdfMatrix(double a, double b, double c, double d, double e, double f)
    {
        Guard.Finite(a, nameof(a), FiniteMessage);
        Guard.Finite(b, nameof(b), FiniteMessage);
        Guard.Finite(c, nameof(c), FiniteMessage);
        Guard.Finite(d, nameof(d), FiniteMessage);
        Guard.Finite(e, nameof(e), FiniteMessage);
        Guard.Finite(f, nameof(f), FiniteMessage);
        A = a;
        B = b;
        C = c;
        D = d;
        E = e;
        F = f;
    }

    #endregion

    #region Methods

    #region Public Methods

    /// <summary>
    /// Returns a matrix that rotates by <paramref name="degrees"/> around (<paramref name="centerX"/>,
    /// <paramref name="centerY"/>); positive angles turn counterclockwise when y goes up.
    /// </summary>
    /// <param name="degrees">The angle, in degrees.</param>
    /// <param name="centerX">The x-coordinate of the centre, in points.</param>
    /// <param name="centerY">The y-coordinate of the centre, in points.</param>
    /// <returns>The rotation.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A value is not finite, or the rotation around the centre
    /// moves points past what a number holds.</exception>
    [AddedVersion("1.3.0")]
    [Description("Returns a matrix that rotates by an angle in degrees around a centre point.")]
    public static PdfMatrix CreateRotation(double degrees, double centerX = 0, double centerY = 0)
    {
        Guard.Finite(degrees, nameof(degrees), FiniteMessage);
        Guard.Finite(centerX, nameof(centerX), FiniteMessage);
        Guard.Finite(centerY, nameof(centerY), FiniteMessage);

        // Reduced to one turn first: % is exact for doubles, so a huge angle keeps its true remainder and the quarter
        // below fits an int on every target framework.
        double angle = degrees % 360;
        // Exact values at quarter turns, so a 90-degree rotation writes 0 rather than 6.1E-17.
        double turns = angle / 90;
        double cos, sin;
        if (turns == Math.Floor(turns))
        {
            int quarter = ((int)turns % 4 + 4) % 4;
            (cos, sin) = quarter switch { 0 => (1d, 0d), 1 => (0d, 1d), 2 => (-1d, 0d), _ => (0d, -1d) };
        }
        else
        {
            double radians = angle * Math.PI / 180;
            (cos, sin) = (Math.Cos(radians), Math.Sin(radians));
        }

        double e = centerX - cos * centerX + sin * centerY;
        double f = centerY - sin * centerX - cos * centerY;
        if (!double.IsFinite(e) || !double.IsFinite(f))
            throw new ArgumentOutOfRangeException(double.IsFinite(e) ? nameof(centerY) : nameof(centerX), "Around this centre, the rotation moves points past what a number holds.");
        return new PdfMatrix(cos, sin, -sin, cos, e, f);
    }

    /// <summary>
    /// Returns a matrix that scales by <paramref name="scaleX"/> across and <paramref name="scaleY"/> up.
    /// </summary>
    /// <param name="scaleX">The horizontal factor.</param>
    /// <param name="scaleY">The vertical factor.</param>
    /// <returns>The scale.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A factor is not finite.</exception>
    [AddedVersion("1.3.0")]
    [Description("Returns a matrix that scales by a horizontal and a vertical factor.")]
    public static PdfMatrix CreateScale(double scaleX, double scaleY)
    {
        Guard.Finite(scaleX, nameof(scaleX), FiniteMessage);
        Guard.Finite(scaleY, nameof(scaleY), FiniteMessage);
        return new PdfMatrix(scaleX, 0, 0, scaleY, 0, 0);
    }

    /// <summary>
    /// Returns a matrix that moves by (<paramref name="x"/>, <paramref name="y"/>) points.
    /// </summary>
    /// <param name="x">The horizontal move, in points.</param>
    /// <param name="y">The vertical move, in points.</param>
    /// <returns>The move.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A value is not finite.</exception>
    [AddedVersion("1.3.0")]
    [Description("Returns a matrix that moves by a horizontal and a vertical distance in points.")]
    public static PdfMatrix CreateTranslation(double x, double y)
    {
        Guard.Finite(x, nameof(x), FiniteMessage);
        Guard.Finite(y, nameof(y), FiniteMessage);
        return new PdfMatrix(1, 0, 0, 1, x, y);
    }

    /// <summary>
    /// Returns whether this matrix has the same six numbers as <paramref name="other"/>.
    /// </summary>
    /// <param name="other">The other matrix.</param>
    /// <returns>True when all six numbers are equal.</returns>
    [AddedVersion("1.3.0")]
    [Description("Returns whether this matrix has the same six numbers as another.")]
    public bool Equals(PdfMatrix other) =>
        A.Equals(other.A) && B.Equals(other.B) && C.Equals(other.C) && D.Equals(other.D) && E.Equals(other.E) && F.Equals(other.F);

    /// <summary>
    /// Returns whether <paramref name="obj"/> is a matrix with the same six numbers.
    /// </summary>
    /// <param name="obj">The object.</param>
    /// <returns>True when it is an equal matrix.</returns>
    [AddedVersion("1.3.0")]
    [Description("Returns whether an object is a matrix with the same six numbers.")]
    public override bool Equals(object? obj) => obj is PdfMatrix other && Equals(other);

    /// <summary>
    /// Returns a hash code for the six numbers.
    /// </summary>
    /// <returns>The hash code.</returns>
    [AddedVersion("1.3.0")]
    [Description("Returns a hash code for the six numbers.")]
    public override int GetHashCode() => HashCode.Combine(A, B, C, D, E, F);

    /// <summary>
    /// Returns the matrix that applies this matrix first and then <paramref name="next"/>.
    /// </summary>
    /// <param name="next">The transform applied after this one.</param>
    /// <returns>The combined transform.</returns>
    [AddedVersion("1.3.0")]
    [Description("Returns the matrix that applies this matrix first and then another.")]
    public PdfMatrix Then(PdfMatrix next) => new(
        A * next.A + B * next.C,
        A * next.B + B * next.D,
        C * next.A + D * next.C,
        C * next.B + D * next.D,
        E * next.A + F * next.C + next.E,
        E * next.B + F * next.D + next.F);

    /// <summary>
    /// Returns the six numbers as <c>[a b c d e f]</c>.
    /// </summary>
    /// <returns>The text.</returns>
    [AddedVersion("1.3.0")]
    [Description("Returns the six numbers of the matrix as text.")]
    public override string ToString() => string.Format(CultureInfo.InvariantCulture, "[{0} {1} {2} {3} {4} {5}]", A, B, C, D, E, F);

    /// <summary>
    /// Returns where the point (<paramref name="x"/>, <paramref name="y"/>) moves under this matrix.
    /// </summary>
    /// <param name="x">The x-coordinate, in points.</param>
    /// <param name="y">The y-coordinate, in points.</param>
    /// <returns>The moved point.</returns>
    [AddedVersion("1.3.0")]
    [Description("Returns where a point moves under this matrix.")]
    public (double X, double Y) TransformPoint(double x, double y) => (A * x + C * y + E, B * x + D * y + F);

    /// <summary>
    /// Returns whether two matrices have the same six numbers.
    /// </summary>
    /// <param name="left">The first matrix.</param>
    /// <param name="right">The second matrix.</param>
    /// <returns>True when equal.</returns>
    [AddedVersion("1.3.0")]
    [Description("Returns whether two matrices have the same six numbers.")]
    public static bool operator ==(PdfMatrix left, PdfMatrix right) => left.Equals(right);

    /// <summary>
    /// Returns whether two matrices differ in any of their six numbers.
    /// </summary>
    /// <param name="left">The first matrix.</param>
    /// <param name="right">The second matrix.</param>
    /// <returns>True when they differ.</returns>
    [AddedVersion("1.3.0")]
    [Description("Returns whether two matrices differ in any of their six numbers.")]
    public static bool operator !=(PdfMatrix left, PdfMatrix right) => !left.Equals(right);

    #endregion

    #endregion

    #region Properties, Indexers

    /// <summary>
    /// Gets the matrix that changes nothing.
    /// </summary>
    [AddedVersion("1.3.0")]
    [Description("Gets the matrix that changes nothing.")]
    public static PdfMatrix Identity => new(1, 0, 0, 1, 0, 0);

    /// <summary>
    /// Gets the first number, the horizontal scale and rotation part.
    /// </summary>
    [AddedVersion("1.3.0")]
    [Description("Gets the first number, the horizontal scale and rotation part.")]
    public double A { get; }

    /// <summary>
    /// Gets the second number, the vertical skew and rotation part.
    /// </summary>
    [AddedVersion("1.3.0")]
    [Description("Gets the second number, the vertical skew and rotation part.")]
    public double B { get; }

    /// <summary>
    /// Gets the third number, the horizontal skew and rotation part.
    /// </summary>
    [AddedVersion("1.3.0")]
    [Description("Gets the third number, the horizontal skew and rotation part.")]
    public double C { get; }

    /// <summary>
    /// Gets the fourth number, the vertical scale and rotation part.
    /// </summary>
    [AddedVersion("1.3.0")]
    [Description("Gets the fourth number, the vertical scale and rotation part.")]
    public double D { get; }

    /// <summary>
    /// Gets the fifth number, the horizontal move in points.
    /// </summary>
    [AddedVersion("1.3.0")]
    [Description("Gets the fifth number, the horizontal move in points.")]
    public double E { get; }

    /// <summary>
    /// Gets the sixth number, the vertical move in points.
    /// </summary>
    [AddedVersion("1.3.0")]
    [Description("Gets the sixth number, the vertical move in points.")]
    public double F { get; }

    #endregion
}
