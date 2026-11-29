using PanelDeck;

internal static class DisplayFollowStateTests
{
    internal static void Run(Action<bool, string> check)
    {
        long now = 0;
        var state = new DisplayFollowState(() => now);
        DisplayFollowSnapshot Read(int seconds = 5, string mode = ScreenFollowModes.Display) => state.Read(mode, seconds);
        void Off(DisplayFollowSnapshot value, string name) => check(value.Decide(false).Mode == "off" && !value.CaptureFrames(true, true, false), name);
        void On(DisplayFollowSnapshot value, string name) => check(value.Decide(false).Mode == "on" && value.CaptureFrames(true, true, false), name);

        state.Attach(true, false);
        On(Read(), "An already-lit display does not wait at startup");
        state.ReportDisplay(true);
        Off(Read(), "Display off also gates FPS");
        state.ReportPower(true);
        state.ReportPower(false);
        now = 100_000;
        Off(Read(), "Resume without a display report remains off beyond the configured delay");
        state.ReportDisplay(true);
        Off(Read(), "Repeated off after resume cannot turn the phone on");
        state.ReportDisplay(false);
        check(Read().Warming, "Actual display on starts warm-up after resume");
        Off(Read(), "Warm-up gates both the phone and FPS");
        now += 4_999;
        state.ReportDisplay(false);
        state.ReportPower(false);
        Off(Read(), "Duplicate on and resume do not complete warm-up early");
        now++;
        On(Read(), "Duplicate on and resume do not extend warm-up");

        state.ReportDisplay(true);
        state.ReportDisplay(false);
        now += 1_000;
        state.ReportDisplay(true);
        now += 10_000;
        Off(Read(), "A second off cancels a pending screen-on");
        state.ReportDisplay(false);
        now += 4_999;
        Off(Read(), "A new on receives a full new delay");
        now++;
        On(Read(), "A new on completes its own delay");

        state.ReportPower(true);
        now += 100;
        state.ReportDisplay(false);
        Off(Read(), "Display-on before resume does not override system sleep");
        state.ReportPower(false);
        now += 4_999;
        Off(Read(), "On-before-resume preserves its observed transition time");
        now++;
        On(Read(), "On-before-resume needs no second display transition");

        state.ReportDisplay(true);
        state.ReportDisplay(false);
        On(Read(0), "Zero delay lights immediately after confirmed on");
        Off(Read(60), "The maximum delay still gates FPS");
        now += 59_999;
        Off(Read(60), "The maximum delay remains off until sixty seconds");
        now++;
        On(Read(60), "The maximum delay releases at sixty seconds");

        state.ReportDisplay(true);
        On(Read(mode: ScreenFollowModes.Power), "Power mode ignores display off for phone and FPS");
        Off(Read(), "Changing to display mode uses the actual off state");
        state.ReportDisplay(false);
        Off(Read(), "Changing mode preserves the active display warm-up");
        On(Read(mode: ScreenFollowModes.Power), "Changing to power mode bypasses warm-up");
        check(!Read(0).CaptureFrames(false, true, false) && !Read(0).CaptureFrames(true, false, false) && !Read(0).CaptureFrames(true, true, true),
            "FPS disabled, phone offline and manual off retain priority");

        state.Attach(false, true);
        var fallback = Read(60);
        check(fallback.FollowMode == ScreenFollowModes.Power && !fallback.DisplayOff && !fallback.Warming, "Unavailable registration publishes the effective power fallback");
        On(fallback, "Unavailable registration does not darken the phone or pause FPS");
        state.ReportPower(true);
        Off(Read(60), "Power fallback still respects system suspend");
        state.ReportPower(false);
        On(Read(60), "Power fallback resumes immediately without display delay");

        // Zero is a valid monotonic timestamp, not an uninitialized sentinel.
        now = 0;
        state.Attach(true, true);
        state.ReportDisplay(false);
        check(Read().Warming, "An on transition at timestamp zero still has a delay");
    }
}
