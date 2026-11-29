namespace PanelDeck;

// System resume is not evidence that a display is on (for example, a wake timer).
// Keep sleep and the last display report together; the UI and SystemEvents can call
// these methods from different threads. Only an observed on/dim starts the delay.
internal sealed class DisplayFollowState
{
    private readonly object gate = new();
    private readonly Func<long> clock;
    private bool available, suspended, lit = true;
    private long? litAt;

    internal DisplayFollowState(Func<long>? clock = null) => this.clock = clock ?? (() => Environment.TickCount64);
    internal bool Available { get { lock (gate) return available; } }
    internal void Attach(bool available, bool off)
    {
        lock (gate) { this.available = available; lit = !off; litAt = null; }
    }
    internal void ReportDisplay(bool off)
    {
        lock (gate) {
            if (off) { lit = false; litAt = null; }
            else if (!lit) { lit = true; litAt = clock(); }
        }
    }
    internal void ReportPower(bool sleeping)
    {
        lock (gate) {
            suspended = sleeping;
            // Invalidate the pre-sleep report. A fresh on/dim report may arrive
            // before or after resume; neither resume nor duplicate reports reset it.
            if (sleeping) { lit = false; litAt = null; }
        }
    }
    internal DisplayFollowSnapshot Read(string mode, int delaySeconds)
    {
        lock (gate) {
            bool follow = available && mode == ScreenFollowModes.Display;
            bool warming = follow && lit && litAt.HasValue && clock() - litAt.Value < Math.Clamp(delaySeconds, 0, 60) * 1000L;
            return new(suspended, available && (!lit || warming), warming,
                follow ? ScreenFollowModes.Display : ScreenFollowModes.Power);
        }
    }
}

internal readonly record struct DisplayFollowSnapshot(bool Suspended, bool DisplayOff, bool Warming, string FollowMode)
{
    internal bool FollowsDisplay => FollowMode == ScreenFollowModes.Display;
    internal ScreenDecision Decide(bool manualOff) => ScreenPolicy.Decide(Suspended, manualOff, DisplayOff, FollowsDisplay, Warming);
    internal bool CaptureFrames(bool enabled, bool online, bool manualOff) => enabled && online && !Suspended && !manualOff && !(FollowsDisplay && DisplayOff);
}
