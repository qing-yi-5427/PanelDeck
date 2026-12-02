using System.Text.Json;

namespace PanelDeck;

internal sealed record GameSample(long Time, float? Fps, float? FrameMs, float? Low, float? GpuLoad, float? GpuTemp)
{
    internal bool Warming => Fps.HasValue && !Low.HasValue;
}

internal sealed record GameSession(long Started, long Ended, GameSample[] Samples);

internal sealed class GameSessions(string file)
{
    // Keep at most four hours at the fastest supported sampling rate (one second).
    private const int MaxSamples = 4 * 3600 + 1;
    private readonly object gate = new();
    private readonly Queue<GameSample> samples = new();
    private long started, latestSampleTime, lastRecorded;
    internal bool Recording { get { lock (gate) return started != 0; } }

    internal void Start(long now)
    {
        lock (gate) {
            if (started != 0) return;
            samples.Clear();
            latestSampleTime = 0;
            lastRecorded = started = now;
        }
    }

    internal void Append(long now, HardwareFrame? frame)
    {
        lock (gate) {
            if (started == 0 || now < started) return;
            if (frame != null && (frame.Timestamp < started || now - frame.Timestamp > 20000 || frame.Timestamp > now + 1000)) frame = null;
            if (frame != null && frame.Timestamp <= latestSampleTime) return;
            if (frame != null) latestSampleTime = frame.Timestamp;
            now = lastRecorded = Math.Max(lastRecorded, now);
            float? Read(string key) => frame?.Metrics.GetValueOrDefault(key)?.Value is float v && float.IsFinite(v) ? v : null;
            samples.Enqueue(new(now, Read("gameFps"), Read("gameFrameTime"), Read("gameFpsLow"), Read("gpuLoad"), Read("gpuTemp")));
            while (samples.Count > MaxSamples || now - samples.Peek().Time > 4 * 3600_000L) samples.Dequeue();
        }
    }

    internal GameSession? Read()
    {
        lock (gate) {
            if (started != 0) return new(started, 0, samples.ToArray());
            if (!File.Exists(file)) return null;
            if (new FileInfo(file).Length > 5 * 1024 * 1024) throw new InvalidDataException("会话文件过大。");
            using var stream = File.OpenRead(file);
            var session = JsonSerializer.Deserialize<GameSession>(stream);
            const long lastUnixMillis = 253402300799999;
            if (session?.Samples == null || session.Samples.Length > MaxSamples || session.Started <= 0 ||
                session.Ended < session.Started || session.Ended > lastUnixMillis)
                throw new InvalidDataException("无法读取游戏会话。");
            long previous = session.Started;
            foreach (var sample in session.Samples) {
                if (sample == null || sample.Time < previous || sample.Time > session.Ended)
                    throw new InvalidDataException("会话中的时间戳无效。");
                previous = sample.Time;
            }
            return session;
        }
    }

    internal void Stop(long now)
    {
        lock (gate) {
            if (started == 0) return;
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            string temp = file + ".tmp";
            try {
                using (var stream = File.Create(temp)) {
                    JsonSerializer.Serialize(stream, new GameSession(started, Math.Max(lastRecorded, now), samples.ToArray()));
                    stream.Flush(flushToDisk: true);
                }
                File.Move(temp, file, overwrite: true);
                started = 0;
                samples.Clear();
            } finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }
}
