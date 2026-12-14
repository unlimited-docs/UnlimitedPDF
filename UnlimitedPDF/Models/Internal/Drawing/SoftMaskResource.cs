namespace UnlimitedPDF.Models.Internal.Drawing;

/// <summary>
/// A luminosity soft mask for a gradient with transparent stops (AC-07): a transparency group that paints the
/// gradient's opacities as gray over the filled area, so each point's opacity follows the stops.
/// </summary>
internal sealed class SoftMaskResource : DrawingResource
{
    #region Fields and Constants

    private readonly double[] _box;
    private readonly ShadingResource _opacities;

    #endregion

    #region Constructors and Finalizers

    /// <param name="opacities">The gray shading of the stops' opacities.</param>
    /// <param name="box">The filled area's bounds in the surface's coordinates: left, bottom, right, top.</param>
    public SoftMaskResource(ShadingResource opacities, double[] box)
    {
        _opacities = opacities;
        _box = box;
    }

    #endregion

    #region Methods

    #region Public Methods

    /// <inheritdoc/>
    public override (string Dictionary, byte[]? Stream) Write(DrawingObjectWriter writer)
    {
        string box = DrawingSyntax.NumberArray(_box);
        string dictionary = $"<< /Type /XObject /Subtype /Form /BBox {box} /Group << /S /Transparency /CS /DeviceGray >> " +
                            $"/Resources << /Shading << /Sh1 {new PdfIndirectReference(writer.ObjectFor(_opacities))} >> >> >>";
        return (dictionary, Encoding.ASCII.GetBytes("/Sh1 sh\n")); // sh = paint the shading over the clip
    }

    #endregion

    #endregion

    #region Properties, Indexers

    /// <inheritdoc/>
    public override string? Category => null;

    /// <inheritdoc/>
    public override string Key => "mask:" + string.Join(",", _box.Select(PdfNumber.Format)) + ";" + _opacities.Key;

    /// <inheritdoc/>
    public override string Prefix => "Mask";

    #endregion
}
