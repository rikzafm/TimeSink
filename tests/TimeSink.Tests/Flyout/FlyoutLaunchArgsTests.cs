using TimeSink.Core.Flyout;

namespace TimeSink.Tests.Flyout;

public class FlyoutLaunchArgsTests
{
    [Fact]
    public void Args_round_trip_including_negative_coordinates()
    {
        var original = new FlyoutLaunchArgs(
            new PxRect(3700, 600, 3724, 624),
            new PxRect(1920, -440, 3840, 640),
            new PxRect(1920, -440, 3840, 592),
            144);

        var parsed = FlyoutLaunchArgs.TryParse(original.ToArgs(), out var result);

        parsed.Should().BeTrue();
        result.Should().Be(original);
    }

    [Fact]
    public void Missing_or_garbled_args_are_rejected()
    {
        FlyoutLaunchArgs.TryParse([], out _).Should().BeFalse();
        FlyoutLaunchArgs.TryParse(["--anchor", "1,2,3"], out _).Should().BeFalse();
    }

    [Fact]
    public void The_screen_to_open_travels_on_the_command_line_and_in_the_hand_off_file()
    {
        var r = new PxRect(1, 2, 3, 4);
        var dailies = new FlyoutLaunchArgs(r, r, r, 96, FlyoutLaunchArgs.DailiesScreen);
        FlyoutLaunchArgs.TryParse(dailies.ToArgs(), out var fromArgs).Should().BeTrue();
        FlyoutLaunchArgs.TryParseFileText(dailies.ToFileText(), out var fromFile).Should().BeTrue();
        fromArgs.Should().Be(dailies);
        fromFile.Should().Be(dailies);
    }

    [Fact]
    public void Arguments_without_a_screen_mean_the_normal_start_as_an_older_file_does()
    {
        const string old = "--anchor\n1,2,3,4\n--monitor\n1,2,3,4\n--work\n1,2,3,4\n--dpi\n96";
        FlyoutLaunchArgs.TryParseFileText(old, out var parsed).Should().BeTrue();
        parsed.Screen.Should().BeNull();
        parsed.ToFileText().Should().Be(old);
    }
}
