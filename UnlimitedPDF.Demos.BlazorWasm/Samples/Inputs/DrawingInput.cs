namespace UnlimitedPDF.Demos.BlazorWasm.Samples.Inputs;

/// <summary>
/// The options of the Drawing demo, with working defaults.
/// </summary>
public sealed class DrawingInput
{
    #region Properties, Indexers

    /// <summary>
    /// Gets or sets whether the picture is clipped to a circle.
    /// </summary>
    public bool ClipToCircle { get; set; } = true;

    /// <summary>
    /// Gets or sets the gradient's end colour, as #rrggbb.
    /// </summary>
    public string EndColor { get; set; } = "#6a00a8";

    /// <summary>
    /// Gets or sets the opacity of the overlapping circles, in percent.
    /// </summary>
    public int OpacityPercent { get; set; } = 70;

    /// <summary>
    /// Gets or sets the page height, in points.
    /// </summary>
    public int PageHeight { get; set; } = 340;

    /// <summary>
    /// Gets or sets the page width, in points.
    /// </summary>
    public int PageWidth { get; set; } = 440;

    /// <summary>
    /// Gets or sets whether a strip is filled with a hatch pattern.
    /// </summary>
    public bool ShowPattern { get; set; } = true;

    /// <summary>
    /// Gets or sets the gradient's start colour, as #rrggbb.
    /// </summary>
    public string StartColor { get; set; } = "#ff7a00";

    #endregion
}
