using System.Security.AccessControl;
using System.Text.Json;

namespace PanelDeck;

// The atomic rename of the staged file is the commit point. On an interrupted
// write, the previous settings remain authoritative, including logon startup.
internal sealed class SettingsCommit(string path)
{
    private readonly string draft = path + ".pending";

    internal void Prepare(Settings next)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        // Being able to create a sibling file does not imply we can replace the
        // current one. Probe DELETE sharing before changing startup or a task.
        try {
            if ((File.GetAttributes(path) & (FileAttributes.ReadOnly | FileAttributes.Directory)) != 0)
                throw new IOException("当前设置文件为只读或路径不可用，请检查后重试。");
            using var probe = new FileInfo(path).Create(FileMode.Open, FileSystemRights.ReadData | FileSystemRights.Delete,
                FileShare.ReadWrite | FileShare.Delete, 4096, FileOptions.None, null);
        } catch (FileNotFoundException) { /* First save. */ }
        using var stream = new FileStream(draft, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        JsonSerializer.Serialize(stream, next, new JsonSerializerOptions { WriteIndented = true });
        stream.Flush(true);
    }
    internal void Publish() => File.Move(draft, path, true);
    internal void Discard() => File.Delete(draft);
    internal bool Recover(Settings last, Action<bool> restoreStartup)
    {
        if (!File.Exists(draft)) return false;
        restoreStartup(last.StartWithWindows);
        Discard();
        return true;
    }
}
