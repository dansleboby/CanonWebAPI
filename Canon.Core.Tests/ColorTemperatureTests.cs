using Canon.Core;

namespace Canon.Core.Tests;

public class ColorTemperatureTests
{
    private const uint Manual = 0x03;
    private const uint SceneIntelligentAuto = 0x16;

    private static readonly uint[] WhiteBalances = [0, 1, 5, 9];
    private static readonly uint[] WithoutColorTemperature = [0, 1, 5];

    private static SettingError? Validate(string requested, uint aeMode = Manual, uint[]? whiteBalances = null, uint[]? temperatures = null) =>
        ColorTemperature.Validate(requested, aeMode, whiteBalances ?? WhiteBalances, temperatures, out _);

    [Theory]
    [InlineData("5200K", 5200u)]
    [InlineData("5200k", 5200u)]
    [InlineData(" 10000 K ", 10000u)]
    public void Temperature_is_read_with_its_unit(string text, uint kelvin)
    {
        Assert.True(ColorTemperature.TryParse(text, out var parsed));
        Assert.Equal(kelvin, parsed);
    }

    // Without the unit, a number is a raw white balance value.
    [Theory]
    [InlineData("5200")]
    [InlineData("K")]
    [InlineData("-5200K")]
    [InlineData("5 200K")]
    [InlineData("99999999999K")]
    [InlineData("Daylight")]
    [InlineData("0x9")]
    [InlineData("")]
    [InlineData(null)]
    public void Anything_else_is_not_a_temperature(string? text) => Assert.False(ColorTemperature.TryParse(text, out _));

    [Fact]
    public void Label_can_be_sent_back()
    {
        Assert.Equal("5200K", ColorTemperature.Format(5200));
        Assert.True(ColorTemperature.TryParse(ColorTemperature.Format(5200), out var parsed));
        Assert.Equal(5200u, parsed);
    }

    [Fact]
    public void Documented_temperatures_are_used_when_the_camera_lists_none()
    {
        // The temperature is only valid once the white balance is "Color Temp" (EDSDK API reference 5.2.36):
        // an empty list before that says nothing about the camera.
        Assert.Equal(new ColorTemperatureRange(2800, 10000, 100), ColorTemperature.GetRange(WhiteBalances, null));
        Assert.Equal(new ColorTemperatureRange(2800, 10000, 100), ColorTemperature.GetRange(WhiteBalances, []));
        Assert.Null(Validate("2800K"));
        Assert.Null(Validate("10000K", temperatures: []));
    }

    [Fact]
    public void Temperatures_listed_by_the_camera_win()
    {
        uint[] listed = [3000, 2500, 2600, 2800];

        Assert.Equal(new ColorTemperatureRange(2500, 3000, 100), ColorTemperature.GetRange(WhiteBalances, listed));
        Assert.Null(Validate("2500K", temperatures: listed));
        Assert.Equal(SettingErrorReason.ValueNotAccepted, Validate("5200K", temperatures: listed)?.Reason);
    }

    [Fact]
    public void Range_of_a_single_temperature_has_the_documented_step()
    {
        Assert.Equal(new ColorTemperatureRange(5200, 5200, 100), ColorTemperature.GetRange(WhiteBalances, [5200]));
    }

    [Fact]
    public void Camera_without_the_color_temperature_white_balance_has_no_range_and_refuses_it()
    {
        var error = Validate("5200K", whiteBalances: WithoutColorTemperature);

        Assert.Null(ColorTemperature.GetRange(WithoutColorTemperature, null));
        Assert.Equal(SettingErrorReason.ValueNotAccepted, error?.Reason);
        Assert.Equal(CameraProperty.WhiteBalance, error!.Property);
        Assert.Equal(["Auto", "Daylight", "Flash"], error.AcceptedValues);
    }

    [Fact]
    public void Camera_that_does_not_list_its_white_balances_is_only_checked_on_the_label_and_the_mode()
    {
        Assert.NotNull(ColorTemperature.GetRange(null, null));
        Assert.Null(ColorTemperature.Validate("5200K", Manual, null, null, out var kelvin));
        Assert.Equal(5200u, kelvin);
    }

    [Theory]
    [InlineData("2700K")]
    [InlineData("10100K")]
    [InlineData("5250K")]
    public void Temperature_out_of_range_or_between_two_steps_is_not_accepted(string requested)
    {
        var error = Validate(requested);

        Assert.Equal(SettingErrorReason.ValueNotAccepted, error?.Reason);
        Assert.Equal(73, error!.AcceptedValues.Count);
        Assert.Equal("2800K", error.AcceptedValues[0]);
        Assert.Equal("10000K", error.AcceptedValues[^1]);
    }

    [Fact]
    public void Temperature_follows_the_rules_of_the_white_balance()
    {
        Assert.Equal(SettingErrorReason.NotSettableInMode, Validate("5200K", SceneIntelligentAuto)?.Reason);
        Assert.Equal(SettingErrorReason.NotSettableInMode, Validate("5200K", whiteBalances: [])?.Reason);
        Assert.Null(ColorTemperature.GetRange([], null));
    }
}
