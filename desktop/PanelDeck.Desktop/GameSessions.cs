using System.Text.Json;

namespace PanelDeck;

internal sealed record GameSample(long Time, float? Fps, float? FrameMs, float? Low, float? GpuLoad, float? GpuTemp)
{
    internal bool Warming => Fps.HasValue && !Low.HasValue;
    internal bool HasReading => Fps.HasValue || FrameMs.HasValue || Low.HasValue || GpuLoad.HasValue || GpuTemp.HasValue;
}

internal sealed record GameSession(long Started, long Ended, GameSample[] Samples, bool Interrupted = false);

internal sealed record GameReplay(long Started, long Ended, bool Interrupted, bool Pinned, string Path)
{
    public override string ToString() {
        var date = DateTimeOffset.FromUnixTimeMilliseconds(Started).ToLocalTime();
        var span = TimeSpan.FromMilliseconds(Math.Max(0, Ended - Started));
        return $"{(Pinned ? "★ " : "")}{date:yyyy-MM-dd HH:mm:ss}  ·  {(int)span.TotalMinutes}分{span.Seconds:00}秒{(Interrupted ? "  ·  已恢复" : "")}";
    }
}

internal sealed class GameSessions(string file)
{
    // Keep at most four hours at the fastest supported sampling rate (one second).
    private const int MaxSamples = 4 * 3600 + 1;
    private const long WindowMs = 4 * 3600_000L, LastUnixMillis = 253402300799999;
    private readonly string history = file + ".history";
    private readonly string journal = file + ".active";
    private readonly string pinned = file + ".pinned";
    private int journalCount;
    internal string? RecoveryNotice { get; private set; }
    private readonly object gate = new();
    private readonly Queue<GameSample> samples = new();
    private long started, latestSampleTime, lastRecorded;
    internal bool Recording { get { lock (gate) return started != 0; } }

    internal void Start(long now)
    {
        lock (gate) {
            if (started != 0) return;
            Recover();
            samples.Clear();
            journalCount = 0;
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
            var point = new GameSample(now, Read("gameFps"), Read("gameFrameTime"), Read("gameFpsLow"), Read("gpuLoad"), Read("gpuTemp"));
            samples.Enqueue(point);
            while (samples.Count > MaxSamples || now - samples.Peek().Time > WindowMs) {
                samples.Dequeue();
                started = samples.Peek().Time;
            }
            try {
                // Append only the new point. Compact rarely, off the UI thread.
                if (journalCount == 0 || journalCount >= MaxSamples * 2) {
                    RewriteJournal();
                } else {
                    File.AppendAllText(journal, JsonSerializer.Serialize(point) + "\n");
                    journalCount++;
                }
            } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
                journalCount = 0; // Retry a full checkpoint at the next sample.
                RecoveryNotice = "临时记录写入失败，仍在内存中采样。请检查可用空间。";
            }
        }
    }

    private void RewriteJournal()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
        string temp = journal + ".tmp";
        try {
            using (var writer = new StreamWriter(temp)) {
                writer.WriteLine(started.ToString(System.Globalization.CultureInfo.InvariantCulture));
                foreach (var sample in samples) writer.WriteLine(JsonSerializer.Serialize(sample));
            }
            File.Move(temp, journal, true);
            journalCount = samples.Count;
            RecoveryNotice = null;
        } finally { File.Delete(temp); }
    }

    // A process killed during append can leave an incomplete last line. Keep
    // the valid prefix. Never replace a useful recording with an empty journal.
    private void Recover()
    {
        if (started != 0 || !File.Exists(journal)) return;
        if (new FileInfo(journal).Length > 12 * 1024 * 1024) throw new InvalidDataException("未完成的记录过大，请检查会话目录。");
        var valid = new Queue<GameSample>();
        long begin = 0, last = 0;
        using (var reader = File.OpenText(journal)) {
            if (long.TryParse(reader.ReadLine(),out begin) && begin is > 0 and <= LastUnixMillis) {
                last = begin;
                while (reader.ReadLine() is { } line) {
                    GameSample? point;
                    try { point = JsonSerializer.Deserialize<GameSample>(line); }
                    catch (JsonException) { break; }
                    if (point == null || point.Time < last || point.Time > LastUnixMillis) break;
                    last = point.Time;
                    valid.Enqueue(point);
                    while (valid.Count > MaxSamples || last - valid.Peek().Time > WindowMs) {
                        valid.Dequeue(); begin = valid.Peek().Time;
                    }
                }
            }
        }
        if (valid.Any(p => p.HasReading)) {
            var saved = TryLoad(file);
            // Stop may already have committed the final recording before exit.
            if (saved == null || saved.Started != begin || saved.Ended < last) {
                Save(new(begin, last, valid.ToArray(), true));
                RecoveryNotice = "已恢复意外中断的记录，保留至最后一个完整采样点。";
            }
        }
        File.Delete(journal);
    }

    internal GameSession? Read()
    {
        lock (gate) {
            if (started != 0) return new(started, 0, samples.ToArray());
            return File.Exists(file) ? Load(file) : null;
        }
    }

    private static GameSession Load(string path)
    {
        if (new FileInfo(path).Length > 5 * 1024 * 1024) throw new InvalidDataException("会话文件过大。");
        using var stream = File.OpenRead(path);
        var session = JsonSerializer.Deserialize<GameSession>(stream);
        if (session?.Samples == null || session.Samples.Length > MaxSamples || session.Started <= 0 ||
            session.Ended < session.Started || session.Ended > LastUnixMillis)
            throw new InvalidDataException("无法读取游戏会话。");
        long previous = session.Started;
        foreach (var sample in session.Samples) {
            if (sample == null || sample.Time < previous || sample.Time > session.Ended)
                throw new InvalidDataException("会话中的时间戳无效。");
            previous = sample.Time;
        }
        return session;
    }

    private static GameSession? TryLoad(string path)
    {
        if (!File.Exists(path)) return null;
        try { return Load(path); }
        catch (Exception ex) when (ex is InvalidDataException or JsonException) { return null; }
    }

    private static void Write(string path, GameSession data)
    {
        string temp = path + ".tmp";
        try {
            using (var stream = File.Create(temp)) {
                JsonSerializer.Serialize(stream, data);
                stream.Flush(flushToDisk: true);
            }
            File.Move(temp, path, overwrite: true);
        } finally { File.Delete(temp); }
    }

    // Keep the existing last-game-session.json readable by older versions.
    // Archive the previous replay first, so either side of a failed rename is playable.
    private void Save(GameSession data)
    {
        Directory.CreateDirectory(history);
        if (TryLoad(file) is { } previous) {
            string key = $"{previous.Started}-{previous.Ended}-{(previous.Interrupted ? 1 : 0)}.json";
            Write(Path.Combine(history,key), previous);
        }
        Write(file,data);
        try {
            foreach (var obsolete in Archived().Skip(4)) File.Delete(obsolete.Path);
        } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
            RecoveryNotice = "旧记录清理失败，下一次保存时重试。";
        }
    }

    private IEnumerable<GameReplay> Archived()
    {
        if (!Directory.Exists(history)) return [];
        var entries = new List<GameReplay>();
        foreach (var path in Directory.EnumerateFiles(history, "*.json")) {
            string[] parts = Path.GetFileNameWithoutExtension(path).Split('-');
            if (parts.Length == 3 && parts[2] is "0" or "1" && long.TryParse(parts[0], out long first)
                    && long.TryParse(parts[1], out long last) && first > 0 && last >= first && last <= LastUnixMillis)
                entries.Add(new(first,last,parts[2] == "1",false,path));
        }
        return entries.OrderByDescending(x => x.Ended);
    }

    internal GameReplay[] History()
    {
        lock (gate) {
            Recover();
            var list = new List<GameReplay>();
            if (TryLoad(file) is { } latest)
                list.Add(new(latest.Started,latest.Ended,latest.Interrupted,false,file));
            else if (File.Exists(file)) RecoveryNotice = "最近一次记录损坏，仍可查看较早的会话。";
            list.AddRange(Archived().Take(4));
            if (TryLoad(pinned) is { } keep) {
                list.RemoveAll(s => s.Started == keep.Started && s.Ended == keep.Ended);
                list.Add(new(keep.Started,keep.Ended,keep.Interrupted,true,pinned));
            }
            return list.DistinctBy(x => (x.Started,x.Ended)).OrderByDescending(x => x.Ended).ToArray();
        }
    }

    internal GameSession Read(GameReplay entry)
    {
        lock (gate) {
            var data = Load(entry.Path);
            if (data.Started != entry.Started || data.Ended != entry.Ended) throw new IOException("历史记录已更新，请重新选择。");
            return data;
        }
    }

    internal void TogglePin(GameReplay entry)
    {
        lock (gate) {
            if (entry.Pinned) File.Delete(pinned);
            else Write(pinned,Read(entry));
        }
    }

    internal bool Stop(long now)
    {
        lock (gate) {
            if (started == 0) return false;
            bool useful = samples.Any(sample => sample.HasReading);
            if (useful) Save(new(started, Math.Max(lastRecorded, now), samples.ToArray()));
            started = 0;
            samples.Clear();
            try { if (File.Exists(journal)) File.Delete(journal); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
                RecoveryNotice = "临时记录将在下次打开时清理。";
            }
            return useful;
        }
    }
}
