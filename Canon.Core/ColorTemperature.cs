using System.Globalization;

namespace Canon.Core;

/// <summary>
/// Color temperatures the camera accepts as a white balance, in kelvins.
/// </summary>
public sealed record ColorTemperatureRange(int Min, int Max, int Step);

/// <summary>
/// White balance given as a color temperature (e.g. "5200K"). For the camera it is two properties: the white balance
/// "Color Temp" and kEdsPropID_ColorTemperature, which is only valid once that white balance is set
/// (EDSDK API reference 5.2.36). Pure functions: no camera needed.
/// </summary>
public static class ColorTemperature
{
    /// <summary>Range documented by the EDSDK API reference (5.2.36), used when the camera lists no temperature.</summary>
    public static ColorTemperatureRange DocumentedRange { get; } = new(2800, 10000, 100);

    public static string Format(uint kelvin) => string.Create(CultureInfo.InvariantCulture, $"{kelvin}K");

    /// <summary>
    /// Reads "5200K". The unit is required: a plain number is a raw white balance value (see <see cref="EdsdkHelper.TryParseValue"/>).
    /// </summary>
    public static bool TryParse(string? text, out uint kelvin)
    {
        kelvin = 0;
        text = text?.Trim();

        return text != null
            && text.EndsWith("K", StringComparison.OrdinalIgnoreCase)
            && uint.TryParse(text.AsSpan(0, text.Length - 1).TrimEnd(), NumberStyles.None, CultureInfo.InvariantCulture, out kelvin);
    }

    /// <summary>
    /// Temperatures that can be requested, or null when the camera does not offer the "Color Temp" white balance.
    /// </summary>
    /// <param name="settableWhiteBalances">White balances the camera accepts now; null when it does not list them.</param>
    /// <param name="settableTemperatures">Temperatures the camera accepts now; null or empty when it does not list them.</param>
    public static ColorTemperatureRange? GetRange(IReadOnlyCollection<uint>? settableWhiteBalances, IReadOnlyCollection<uint>? settableTemperatures)
    {
        if (settableWhiteBalances != null && !settableWhiteBalances.Contains((uint)EDSDK.WhiteBalance_ColorTemp))
            return null;

        if (settableTemperatures is not { Count: > 0 })
            return DocumentedRange;

        var sorted = settableTemperatures.Distinct().Order().Select(kelvin => (int)kelvin).ToList();
        var step = sorted.Count > 1 ? sorted.Zip(sorted.Skip(1), (low, high) => high - low).Min() : DocumentedRange.Step;

        return new ColorTemperatureRange(sorted[0], sorted[^1], step);
    }

    /// <summary>
    /// Checks a requested temperature before anything is written, with the rules and the errors of the white balance.
    /// </summary>
    /// <returns>Null when the temperature can be written, otherwise why it cannot.</returns>
    public static SettingError? Validate(string requested, uint aeMode, IReadOnlyCollection<uint>? settableWhiteBalances,
        IReadOnlyCollection<uint>? settableTemperatures, out uint kelvin)
    {
        var readable = TryParse(requested, out kelvin);
        var whiteBalance = readable ? EdsdkHelper.FormatRawValue((uint)EDSDK.WhiteBalance_ColorTemp) : requested;

        var error = CameraSettingRules.Validate(CameraProperty.WhiteBalance, whiteBalance, aeMode, settableWhiteBalances, out _);
        if (error != null)
            return error with { RequestedValue = requested };

        var accepted = settableTemperatures is { Count: > 0 } ? settableTemperatures.Order().ToList() : ListDocumented();
        if (accepted.Contains(kelvin))
            return null;

        var labels = accepted.Select(Format).ToList();
        return new SettingError(CameraProperty.WhiteBalance, requested, SettingErrorReason.ValueNotAccepted, labels,
            $"The camera does not accept whiteBalance '{Format(kelvin)}' now. Accepted temperatures: {labels[0]} to {labels[^1]}.");
    }

    private static List<uint> ListDocumented()
    {
        var kelvins = new List<uint>();
        for (var kelvin = DocumentedRange.Min; kelvin <= DocumentedRange.Max; kelvin += DocumentedRange.Step)
            kelvins.Add((uint)kelvin);
        return kelvins;
    }
}
