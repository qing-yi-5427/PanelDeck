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
            var original = File.ReadAllBytes(path);
            sessions.Start(start);
            check(!sessions.Stop(start + 50) && !sessions.Recording && File.ReadAllBytes(path).SequenceEqual(original),
                "An empty session preserves the previous replay");
            sessions.Start(start);
            sessions.Append(start + 1000, null);
            check(!sessions.Stop(start + 1500) && File.ReadAllBytes(path).SequenceEqual(original),
                "An outage with no metrics also preserves the previous replay");
            sessions.Start(start);
            sessions.Append(start + 1000, frame with { Metrics = new() { ["gpuLoad"] = new("GPU","%",0,null) } });
            check(sessions.Stop(start + 1500) && sessions.Read()!.Samples.Single().GpuLoad == 0,
                "A GPU-only session with a valid zero is still saved");
            sessions.Start(start);
            sessions.Append(start + 1000, frame);
            sessions.Append(start + 5 * 3600000, null);
            check(sessions.Read() is { Samples.Length: 1 } clipped && clipped.Started == clipped.Samples[0].Time,
                "Rolling four-hour sessions begin at the first retained sample");
            File.WriteAllText(path, """{"Started":1,"Ended":2,"Samples":[{"Time":3}]}""");
            try { new GameSessions(path).Read(); throw new Exception("Accepted invalid replay"); }
            catch (InvalidDataException) { check(true, "Invalid persisted replay is rejected"); }

            var archive = Path.Combine(dir.FullName,"history.json");
            var interrupted = new GameSessions(archive);
            interrupted.Start(start);
            interrupted.Append(start+1000,frame);
            interrupted.Append(start+2000,null);
            File.AppendAllText(archive + ".active","{\"Time\":");
            var reopened = new GameSessions(archive);
            var recovered = reopened.History().Single();
            check(recovered.Interrupted && reopened.Read(recovered).Samples.Length == 2 && !File.Exists(archive+".active"),
                "Restore valid journal prefix including gaps after a truncated write");
            check(new GameSessions(archive).History().Length == 1, "Recovery is idempotent");
            reopened.TogglePin(recovered);
            for (int i=1;i<=7;i++) {
                long t = start + i*5000;
                reopened.Start(t); reopened.Append(t+1000,frame with { Timestamp=t+1000 }); reopened.Stop(t+2000);
            }
            var choices = reopened.History();
            check(choices.Length == 6 && choices.First().Started == start + 35000 && choices.Last().Pinned &&
                reopened.Read(choices.Last()).Interrupted && Directory.GetFiles(archive+".history","*.json").Length == 4,
                "Five recent games plus one pinned interrupted replay survive rotation");
            reopened.TogglePin(choices.Last());
            check(reopened.History().Length == 5, "Removing old pin preserves all recent games");
            reopened.Start(start+50000); reopened.Append(start+51000,null);
            var resume = new GameSessions(archive);
            check(resume.History().First().Started == choices[0].Started && !File.Exists(archive+".active"), "Discard interrupted empty session without replacing latest");
            resume.Start(start+60000); resume.Append(start+61000,frame with { Timestamp=start+61000 });
            new GameSessions(archive).Start(start+70000);
            check(new GameSessions(archive).History().First().Interrupted, "Starting a new game first recovers previous unfinished recording");
        }
        finally { dir.Delete(true); }
    }
}
