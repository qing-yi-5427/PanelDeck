using System.IO.Compression;
using System.Text.Json;

namespace PanelDeck;

public sealed partial class ThemePacks
{
    internal sealed record PreparedArchive(ThemePackDescriptor Theme, Dictionary<string, byte[]> Files);
    internal sealed class ReplacementRequired(ThemePackDescriptor theme) : IOException("同 ID 的主题已存在。")
    {
        internal ThemePackDescriptor Existing { get; } = theme;
    }

    internal static PreparedArchive OpenArchive(string path)
    {
        using var stream = File.OpenRead(path);
        if (stream.Length > 34L * MiB) throw new InvalidDataException("主题 ZIP 超过大小限制。");
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
        if (zip.Entries.Count is < 2 or > 27) throw new InvalidDataException("请选择一个完整的主题 ZIP。");
        var files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string? folder = null;
        int total = 0;
        foreach (var entry in zip.Entries) {
            string[] parts = entry.FullName.Replace('\\', '/').Split('/');
            string parent = parts.Length == 1 ? "" : parts[0];
            if (parts.Length > 2 || (parts.Length == 2 && !ValidArchiveId(parent)) ||
                (folder != null && parent != folder))
                throw new InvalidDataException("主题文件必须位于同一层目录。");
            folder = parent;
            string name = parts[^1];
            if (name.Length == 0 && parts.Length == 2 && entry.Length == 0) continue;
            if (!names.Add(name)) throw new InvalidDataException("主题 ZIP 内含重名文件。");
            int limit = name switch {
                "theme.json" => 16 * 1024,
                "theme.css" => MiB,
                _ when AssetName.IsMatch(name) && !IsDeviceName(Path.GetFileNameWithoutExtension(name)) && MimeFor(name) != null => 12 * MiB,
                _ => throw new InvalidDataException("主题 ZIP 内含不支持的文件。")
            };
            if (entry.Length <= 0 || entry.Length > limit)
                throw new InvalidDataException($"「{name}」为空或超过单文件大小限制。");
            if (total + entry.Length > 32L * MiB + 16 * 1024)
                throw new InvalidDataException($"读取「{name}」时主题总大小超出限制。");
            byte[] bytes = new byte[(int)entry.Length];
            using var input = entry.Open();
            input.ReadExactly(bytes);
            if (input.ReadByte() != -1) throw new InvalidDataException("ZIP 文件大小不匹配。");
            files.Add(name, bytes);
            total += bytes.Length;
        }
        byte[] Read(string name, int limit) {
            if (!files.TryGetValue(name, out var data)) throw new InvalidDataException($"主题 ZIP 缺少「{name}」。");
            if (data.Length > limit) throw new InvalidDataException($"「{name}」超过允许的文件或主题大小。");
            return data;
        }
        var json = Read("theme.json", 16 * 1024).AsSpan();
        if (json.StartsWith(System.Text.Encoding.UTF8.Preamble)) json = json[System.Text.Encoding.UTF8.Preamble.Length..];
        string? id = JsonSerializer.Deserialize<Manifest>(json, Json)?.Id;
        if (id == null || !ValidArchiveId(id) || (folder?.Length > 0 && id != folder))
            throw new InvalidDataException("主题 ID 无效、与内置主题重名或与目录不一致。");
        var pack = ValidatePack(id, Read);
        if (pack == null || files.Count != pack.Files.Count + 1)
            throw new InvalidDataException("主题清单无效或包含未声明的文件。");
        return new(pack.Descriptor, files);
    }

    private static bool IsDeviceName(string name)
    {
        string upper = name.ToUpperInvariant();
        return upper is "CON" or "PRN" or "AUX" or "NUL" ||
            (upper.Length == 4 && upper[3] is >= '0' and <= '9' && (upper.StartsWith("COM") || upper.StartsWith("LPT")));
    }

    private static bool ValidArchiveId(string id) =>
        PanelThemes.IsPackId(id) && !PanelThemes.IsKnown(id) && !IsDeviceName(id);

    internal string? InstallArchive(PreparedArchive archive, string? replaceVersion = null)
    {
        lock (gate) {
            ObjectDisposedException.ThrowIf(disposed, this);
            Directory.CreateDirectory(Root);
            if (!IsUnlinkedDirectory()) throw new IOException("主题目录不可用。");
            Refresh(force: true);
            string id = archive.Theme.Id;
            string destination = Path.Combine(Root, id);
            var old = Directory.Exists(destination) ? ReadPack(destination, id) ??
                throw new IOException("同名目录无法识别为完整主题，原目录已保留。") : null;
            if (old != null && replaceVersion != old.Descriptor.Version) throw new ReplacementRequired(old.Descriptor);
            if (old == null && replaceVersion != null) throw new IOException("原主题已变动，请重新导入。");
            var other = current.Values.Where(p => p.Descriptor.Id != id).ToArray();
            if (other.Length >= 64 || other.Sum(p => p.Files.Values.Sum(f => f.Bytes.Length)) +
                archive.Files.Where(f => f.Key != "theme.json").Sum(f => f.Value.Length) > 96 * MiB)
                throw new IOException("导入后将超过 64 个主题或 96 MiB 的目录上限。");
            string stage = Path.Combine(Root, ".import-" + Guid.NewGuid().ToString("N"));
            string backup = Path.Combine(Root, ".rollback-" + id);
            Directory.CreateDirectory(stage);
            bool movedOld = false;
            try {
                foreach (var (name, bytes) in archive.Files) File.WriteAllBytes(Path.Combine(stage, name), bytes);
                var next = ReadPack(stage, id);
                if (next?.Descriptor.Version != archive.Theme.Version) throw new IOException("写入后的主题校验失败。");
                var published = new Dictionary<string, Pack>(current, StringComparer.Ordinal) { [id] = next };
                if (old != null) {
                    if (Directory.Exists(backup)) Directory.Move(backup, Path.Combine(Root, ".saved-" + id + "-" + Guid.NewGuid().ToString("N")));
                    Directory.Move(destination, backup);
                    movedOld = true;
                }
                try { Directory.Move(stage, destination); }
                catch { if (movedOld) Directory.Move(backup, destination); throw; }
                current = published;
            } finally {
                if (Directory.Exists(stage)) DeleteKnownFiles(stage, archive.Files.Keys);
            }
            if (movedOld) {
                // Hand-edited packs can have project files alongside their assets.
                // Keep their complete old directory if it contains anything extra.
                try {
                    if (DeleteKnownFiles(backup, old!.Files.Keys.Append("theme.json"))) return null;
                    string saved = Path.Combine(Root, ".saved-" + id + "-" + Guid.NewGuid().ToString("N"));
                    Directory.Move(backup, saved);
                    return saved;
                }
                catch (IOException) { return backup; }
                catch (UnauthorizedAccessException) { return backup; }
            }
            return null;
        }
    }

    private static bool DeleteKnownFiles(string directory, IEnumerable<string> known)
    {
        var expected = known.ToHashSet(StringComparer.Ordinal);
        var entries = new DirectoryInfo(directory).GetFileSystemInfos();
        if (entries.Any(e => !expected.Contains(e.Name) || (e.Attributes & (FileAttributes.ReparsePoint | FileAttributes.Directory)) != 0)) return false;
        foreach (var entry in entries) entry.Delete();
        Directory.Delete(directory);
        return true;
    }

    private void RecoverInterruptedImports()
    {
        foreach (var backup in Directory.EnumerateDirectories(Root, ".rollback-*")) {
            var id = Path.GetFileName(backup)[".rollback-".Length..];
            if (!ValidArchiveId(id) || Directory.Exists(Path.Combine(Root, id)) || ReadPack(backup, id) == null) continue;
            Directory.Move(backup, Path.Combine(Root, id));
        }
    }
}
