using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32.SafeHandles;

namespace PanelDeck;

public sealed record ThemePackDescriptor(string Id, string Name, string Description, bool Landscape, string[] Assets, string Version)
{
    public IReadOnlyDictionary<string, string>? Digests { get; init; }
}

public sealed partial class ThemePacks : IDisposable
{
    private const int MiB = 1024 * 1024;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly Regex AssetName = new(@"\A[A-Za-z0-9][A-Za-z0-9_-]{0,63}\.[A-Za-z0-9]+\z", RegexOptions.CultureInvariant);
    private readonly object gate = new();
    private volatile Dictionary<string, Pack> current = new(StringComparer.Ordinal);
    private long nextScan;
    private FileSystemWatcher? watcher;
    private int dirty = 1;
    private int watchFailed;
    private bool disposed;

    private sealed record Manifest(string Id, string Name, string? Description, bool Landscape, string[] Assets);
    private sealed record Pack(ThemePackDescriptor Descriptor, Dictionary<string, Asset> Files);
    internal sealed record Asset(string Mime, byte[] Bytes);

    public string Root { get; }

    public ThemePacks(string? root = null) =>
        Root = Path.GetFullPath(root ?? Path.Combine(Settings.DirectoryPath, "themes"));

    public bool Contains(string? id) => id != null && current.ContainsKey(id);
    public bool IsKnown(string? id) => PanelThemes.IsKnown(id) || Contains(id);
    public string EffectiveTheme(string id) => id.Length == 0 || IsKnown(id) ? id : "classic";

    public ThemePackDescriptor[] Catalog => current.Values.Select(pack => pack.Descriptor).ToArray();
    internal bool HasPendingChanges => Volatile.Read(ref dirty) != 0;
    public ThemePackDescriptor[] Refresh(bool force = false, bool checkNow = false)
    {
        lock (gate) {
            bool due = Environment.TickCount64 >= nextScan;
            if (!disposed && (force || checkNow || due)) {
                if (force || watcher == null || Volatile.Read(ref dirty) != 0 || !Directory.Exists(Root)) {
                    Interlocked.Exchange(ref dirty, 0);
                    UpdateWatcher();
                    current = Scan();
                }
                nextScan = Environment.TickCount64 + 1000;
            }
            return Catalog;
        }
    }

    private void UpdateWatcher()
    {
        if (Interlocked.Exchange(ref watchFailed, 0) != 0 || !Directory.Exists(Root)) {
            watcher?.Dispose();
            watcher = null;
        }
        if (watcher != null) return;
        FileSystemWatcher? candidate = null;
        try {
            if (!IsUnlinkedDirectory()) return;
            candidate = new FileSystemWatcher(Root) { IncludeSubdirectories = true };
            candidate.Changed += (_, _) => Interlocked.Exchange(ref dirty, 1);
            candidate.Created += (_, _) => Interlocked.Exchange(ref dirty, 1);
            candidate.Deleted += (_, _) => Interlocked.Exchange(ref dirty, 1);
            candidate.Renamed += (_, _) => Interlocked.Exchange(ref dirty, 1);
            candidate.Error += (_, _) => {
                Interlocked.Exchange(ref watchFailed, 1);
                Interlocked.Exchange(ref dirty, 1);
            };
            candidate.EnableRaisingEvents = true;
            watcher = candidate;
        }
        catch (ArgumentException) { candidate?.Dispose(); }
        catch (IOException) { candidate?.Dispose(); }
        catch (UnauthorizedAccessException) { candidate?.Dispose(); }
    }

    public void Dispose()
    {
        lock (gate) {
            disposed = true;
            watcher?.Dispose();
            watcher = null;
        }
    }

    internal Asset? Find(string id, string name, string? version)
    {
        if (!current.TryGetValue(id, out var pack) || (version != null && version != pack.Descriptor.Version))
            return null;
        return pack.Files.GetValueOrDefault(name);
    }

    private Dictionary<string, Pack> Scan()
    {
        var packs = new Dictionary<string, Pack>(StringComparer.Ordinal);
        int bytes = 0;
        try {
            if (!IsUnlinkedDirectory()) return packs;
            RecoverInterruptedImports();
            foreach (var directory in Directory.EnumerateDirectories(Root).Order(StringComparer.Ordinal)) {
                var id = Path.GetFileName(directory);
                if (!PanelThemes.IsPackId(id) || PanelThemes.IsKnown(id)) continue;
                var pack = ReadPack(directory, id);
                if (pack == null) continue;
                int size = pack.Files.Values.Sum(file => file.Bytes.Length);
                if (bytes + size > 96 * MiB) continue;
                packs[id] = pack;
                bytes += size;
                if (packs.Count == 64) break;
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return packs;
    }

    private bool IsUnlinkedDirectory()
    {
        // Reject reparse points on the way to the root as well as inside it.
        for (var directory = new DirectoryInfo(Root); directory != null; directory = directory.Parent)
            if (!directory.Exists || directory.Attributes.HasFlag(FileAttributes.ReparsePoint)) return false;
        return true;
    }

    private static Pack? ReadPack(string directory, string id)
    {
        try {
            if (File.GetAttributes(directory).HasFlag(FileAttributes.ReparsePoint)) return null;
            return ValidatePack(id, (name, limit) => ReadFile(directory, name, limit));
        }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
        catch (JsonException) { return null; }
    }

    private static Pack? ValidatePack(string id, Func<string, int, byte[]> read)
    {
        var manifestBytes = read("theme.json", 16 * 1024);
        var json = manifestBytes.AsSpan();
        if (json.StartsWith(Encoding.UTF8.Preamble)) json = json[Encoding.UTF8.Preamble.Length..];
        var manifest = JsonSerializer.Deserialize<Manifest>(json, Json);
        if (manifest == null || manifest.Id != id || !ValidText(manifest.Name, 80) ||
            (manifest.Description != null && manifest.Description.Length != 0 && !ValidText(manifest.Description, 300)) ||
            manifest.Assets == null || manifest.Assets.Length > 24)
            return null;
        var files = new Dictionary<string, Asset>(StringComparer.Ordinal);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var style = read("theme.css", MiB);
        files.Add("theme.css", new("text/css; charset=utf-8", style));
        int bytes = style.Length;
        foreach (var name in manifest.Assets) {
            if (name == null || !AssetName.IsMatch(name) || !names.Add(name) || MimeFor(name) is not { } mime) return null;
            var file = read(name, Math.Min(12 * MiB, 32 * MiB - bytes));
            bytes += file.Length;
            files.Add(name, new(mime, file));
        }
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Append(hash, manifestBytes);
        foreach (var (name, file) in files.OrderBy(pair => pair.Key, StringComparer.Ordinal)) {
            Append(hash, Encoding.UTF8.GetBytes(name));
            Append(hash, file.Bytes);
        }
        var version = Convert.ToHexStringLower(hash.GetHashAndReset());
        var descriptor = new ThemePackDescriptor(id, manifest.Name.Trim(), manifest.Description?.Trim() ?? "", manifest.Landscape, manifest.Assets, version) {
            Digests = files.ToDictionary(f => f.Key, f => Convert.ToHexStringLower(SHA256.HashData(f.Value.Bytes)), StringComparer.Ordinal)
        };
        return new(descriptor, files);
    }

    private static bool ValidText(string? text, int max) =>
        !string.IsNullOrWhiteSpace(text) && text.Length <= max && !text.Any(char.IsControl);

    private static void Append(IncrementalHash hash, byte[] bytes)
    {
        Span<byte> size = stackalloc byte[sizeof(int)];
        BinaryPrimitives.WriteInt32LittleEndian(size, bytes.Length);
        hash.AppendData(size);
        hash.AppendData(bytes);
    }

    private static byte[] ReadFile(string directory, string name, int limit)
    {
        var path = Path.Combine(directory, name);
        if ((File.GetAttributes(path) & (FileAttributes.ReparsePoint | FileAttributes.Directory)) != 0)
            throw new IOException();
        using var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (OperatingSystem.IsWindows()) ValidateWindowsHandle(path, stream.SafeFileHandle);
        long size = stream.Length;
        if (size == 0 || size > limit) throw new IOException();
        var bytes = new byte[(int)size];
        stream.ReadExactly(bytes);
        return bytes;
    }

    private static void ValidateWindowsHandle(string path, SafeFileHandle handle)
    {
        // Validate the open file itself. A junction can be replaced between path checks and open.
        string expected = path.StartsWith(@"\\", StringComparison.Ordinal) ? @"\\?\UNC\" + path[2..] : @"\\?\" + path;
        var final = new StringBuilder(expected.Length + 1);
        uint length = GetFinalPathNameByHandle(handle, final, (uint)final.Capacity, 0);
        if (length == 0 || length >= final.Capacity || !string.Equals(expected, final.ToString(), StringComparison.OrdinalIgnoreCase) ||
            !GetFileInformationByHandleEx(handle, 1, out var standard, (uint)Marshal.SizeOf<FileStandardInfo>()) ||
            standard.NumberOfLinks != 1)
            throw new IOException();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct FileStandardInfo
    {
        public long AllocationSize;
        public long EndOfFile;
        public uint NumberOfLinks;
        public byte DeletePending;
        public byte Directory;
    }

    [DllImport("kernel32.dll", EntryPoint = "GetFinalPathNameByHandleW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern uint GetFinalPathNameByHandle(SafeFileHandle handle, StringBuilder path, uint capacity, uint flags);

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetFileInformationByHandleEx(SafeFileHandle handle, int infoClass, out FileStandardInfo info, uint size);

    private static string? MimeFor(string name) => Path.GetExtension(name).ToLowerInvariant() switch {
        ".png" => "image/png", ".jpg" or ".jpeg" => "image/jpeg", ".webp" => "image/webp",
        ".gif" => "image/gif", ".avif" => "image/avif", ".woff" => "font/woff", ".woff2" => "font/woff2", _ => null
    };
}
