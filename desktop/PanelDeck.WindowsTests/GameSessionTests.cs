using PanelDeck;

internal static class GameSessionTests
{
    internal static void Run(Action<bool, string> check)
    {
        var dir = Directory.CreateTempSubdirectory("PanelDeck-Replay-");
        try {
            string path = Path.Combine(dir.FullName, "last.json");
            var sessions = new GameSessions(path);
            const long start = 200000;
            var frame = new HardwareFrame(start + 1000, "CPU", "GPU", new() {
                ["gameFps"] = new("FPS","FPS",72,null), ["gameFrameTime"] = new("帧时间","ms",13.9f,null),
                ["gpuLoad"] = new("GPU","%",90,null), ["gpuTemp"] = new("GPU","°C",67,null)
            }, [], null);
            sessions.Append(start, frame);
            check(sessions.Read() == null && !File.Exists(path), "Playback does not record until started");
            sessions.Start(start);
            sessions.Append(start + 1000, frame);
            sessions.Append(start + 2000, frame);
            sessions.Append(start + 3000, null);
            sessions.Append(start + 31000, frame);
            sessions.Stop(start + 32000);
            var saved = new GameSessions(path).Read()!;
            check(saved.Samples.Length == 3 && saved.Samples[0].GpuTemp == 67 && saved.Samples[0].FrameMs == 13.9f &&
                saved.Samples[0].Warming && saved.Samples.Skip(1).All(s => s.Fps == null && s.GpuLoad == null),
                "Saved playback aligns hardware and frame metrics and retains explicit missing samples and warmup");
            sessions.Start(start);
            sessions.Append(start + 1000, frame);
            sessions.Append(start + 5 * 3600000, null);
            check(sessions.Read()!.Samples.Length == 1, "Recording retains at most the most recent four hours");
            File.WriteAllText(path, """{"Started":1,"Ended":2,"Samples":[{"Time":3}]}""");
            try { new GameSessions(path).Read(); throw new Exception("Accepted invalid replay"); }
            catch (InvalidDataException) { check(true, "Invalid persisted replay is rejected"); }
        }
        finally { dir.Delete(true); }
    }
}
