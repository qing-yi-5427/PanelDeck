using System.Net;
using System.IO.Compression;
using System.Net.Http.Json;
using System.Runtime.InteropServices;
using System.Text.Json;
using PanelDeck;

internal static class ThemePackTests
{
    public static async Task Run(Snapshot frame, string token, Action<bool, string> check)
    {
        var temp = Directory.CreateTempSubdirectory("PanelDeck-ThemePacks-");
        try {
            ExerciseArchive(Path.Combine(temp.FullName, "imports"), check);
            using var packs = new ThemePacks(Path.Combine(temp.FullName, "themes"));
            string selected = "";
            await using var server = new LanServer("127.0.0.1", 0,
                () => frame with { PanelTheme = packs.EffectiveTheme(selected) }, () => token,
                new PairingWindow(), (_, _) => { }, () => { },
                (theme, _) => Task.FromResult(selected = theme), packs);
            await server.Start();
            using var client = new HttpClient { BaseAddress = new Uri(server.Address), Timeout = TimeSpan.FromSeconds(5) };
            async Task<ThemePackDescriptor[]> Catalog() =>
                await client.GetFromJsonAsync<ThemePackDescriptor[]>("/api/themes") ?? throw new Exception("Null theme catalog");
            async Task<ThemePackDescriptor[]> WaitFor(Func<ThemePackDescriptor[], bool> condition) {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                while (!timeout.IsCancellationRequested) {
                    var catalog = await Catalog();
                    if (condition(catalog)) return catalog;
                    await Task.Delay(70, timeout.Token);
                }
                throw new Exception("Theme catalog did not refresh");
            }

            check((await Catalog()).Length == 0, "Catalog is empty before installation");
            const string id = "desk-test";
            const string route = "/theme-packs/desk-test/";
            const string original = "body{color:red}";
            var directory = Install(packs.Root, id, "Test panel", ["art.png"], original);
            byte[] image = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jtzsAAAAASUVORK5CYII=");
            File.WriteAllBytes(Path.Combine(directory, "art.png"), image);
            File.WriteAllText(Path.Combine(directory, "private.png"), "unlisted");
            Install(packs.Root, "classic", "Built-in conflict", [], original);
            Install(packs.Root, "escape", "Invalid asset path", ["../art.png"], original);
            Install(packs.Root, "script", "Disallowed resource", ["main.js"], original);
            if (OperatingSystem.IsWindows()) {
                var linked = Install(packs.Root, "linked", "Linked resource", ["art.png"], original);
                var outside = Path.Combine(temp.FullName, "outside.png");
                File.WriteAllBytes(outside, image);
                check(CreateHardLink(Path.Combine(linked, "art.png"), outside, IntPtr.Zero), "Create an isolated hard-link fixture");
            }
            var catalog = await WaitFor(items => items.Length == 1 && items[0].Id == id);
            var first = catalog.Single();
            check(first.Name == "Test panel" && first.Landscape && first.Assets.SequenceEqual(["art.png"]) &&
                first.Version.Length == 64 && first.Version.All(Uri.IsHexDigit), "Manifest and content hash are present in the catalog");
            check(await client.GetStringAsync(route + "theme.css?v=" + first.Version) == original, "Versioned stylesheet serves its exact content");
            using var assetResponse = await client.GetAsync(route + "art.png?v=" + first.Version);
            check(assetResponse.Content.Headers.ContentType?.MediaType == "image/png" &&
                (await assetResponse.Content.ReadAsByteArrayAsync()).SequenceEqual(image), "Declared asset serves its declared type and exact content");
            foreach (var path in new[] { route + "private.png", route + "theme.json", route + "..%2fart.png", route + "art.png?v=" + new string('0', 64) }) {
                using var rejected = await client.GetAsync(path);
                check(rejected.StatusCode == HttpStatusCode.NotFound, "Unlisted path or unmatched version rejected: " + path);
            }
            client.DefaultRequestHeaders.Authorization = new("Bearer", token);
            using var pick = await client.PostAsJsonAsync("/api/phone/theme", new { theme = id });
            check(pick.IsSuccessStatusCode && selected == id, "Phone endpoint accepts an installed external pack");

            // Same length and restored timestamps must still produce a new content version.
            var imagePath = Path.Combine(directory, "art.png");
            var originalTime = File.GetLastWriteTimeUtc(imagePath);
            image[^1] ^= 1;
            File.WriteAllBytes(imagePath, image);
            File.SetLastWriteTimeUtc(imagePath, originalTime);
            var second = (await WaitFor(items => items.SingleOrDefault()?.Version != first.Version && items.Length == 1)).Single();
            check(second.Version != first.Version, "Asset changes invalidate the whole pack version");
            using var old = await client.GetAsync(route + "theme.css?v=" + first.Version);
            check(old.StatusCode == HttpStatusCode.NotFound, "Stale version cannot serve the new release under an old URL");
            check((await client.GetByteArrayAsync(route + "art.png?v=" + second.Version)).SequenceEqual(image), "New version serves matching asset bytes");
            check((await client.GetByteArrayAsync(route + "art.png")).SequenceEqual(image), "Unversioned relative CSS asset resolves to the current bytes");

            File.Delete(Path.Combine(directory, "theme.css"));
            check((await WaitFor(items => items.Length == 0)).Length == 0, "Removing a required package file removes that package");
            using var afterDelete = await client.GetAsync(route + "art.png?v=" + second.Version);
            check(afterDelete.StatusCode == HttpStatusCode.NotFound &&
                (await client.GetStringAsync("/api/preview")).Contains("\"panelTheme\":\"classic\"", StringComparison.Ordinal),
                "Deleted selection falls back to classic and resources are inaccessible");
            File.WriteAllText(Path.Combine(directory, "theme.css"), original);
            check((await WaitFor(items => items.Length == 1)).Single().Version == second.Version,
                "An intact package restored later has the same content version");
        } finally {
            temp.Delete(recursive: true);
        }
    }

    [DllImport("kernel32.dll", EntryPoint = "CreateHardLinkW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CreateHardLink(string newFile, string existingFile, IntPtr reserved);

    private static void ExerciseArchive(string directory, Action<bool, string> check)
    {
        Directory.CreateDirectory(directory);
        using var packs = new ThemePacks(Path.Combine(directory, "themes"));
        const string id = "zip-example";
        ThemePacks.PreparedArchive Prepare(string color, bool nested, bool missing = false) {
            string archive = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".zip");
            string prefix = nested ? id + "/" : "";
            using (var zip = ZipFile.Open(archive, ZipArchiveMode.Create)) {
                void Write(string name, string data) { using var output = new StreamWriter(zip.CreateEntry(prefix + name).Open()); output.Write(data); }
                Write("theme.json", JsonSerializer.Serialize(new { id, name = "Imported theme", landscape = true, assets = new[] { "art.png" } }));
                Write("theme.css", "body{color:" + color + "}");
                if (!missing) Write("art.png", "synthetic fixture");
            }
            return ThemePacks.OpenArchive(archive);
        }
        var first = Prepare("red", true);
        check(packs.InstallArchive(first) == null && packs.Contains(id) &&
            packs.Find(id, "theme.css", first.Theme.Version) != null, "A single-folder ZIP installs and its version can be previewed");
        var next = Prepare("blue", false);
        try { packs.InstallArchive(next); throw new Exception("Missing replacement confirmation"); }
        catch (ThemePacks.ReplacementRequired conflict) { check(conflict.Existing.Version == first.Theme.Version, "Same id requests confirmation for the installed version"); }
        try { Prepare("broken", true, true); throw new Exception("Incomplete zip was accepted"); }
        catch (InvalidDataException ex) {
            check(ex.Message.Contains("art.png", StringComparison.Ordinal), "An incomplete ZIP names the missing asset");
            check(packs.Find(id, "theme.css", first.Theme.Version) != null, "Invalid update leaves the previous version usable");
        }
        try { packs.InstallArchive(next, "outdated"); throw new Exception("Stale confirmation was accepted"); }
        catch (ThemePacks.ReplacementRequired) { }
        var source = Path.Combine(packs.Root, id, "notes.txt");
        File.WriteAllText(source, "my project note");
        string? backup = packs.InstallArchive(next, first.Theme.Version);
        check(backup != null && File.ReadAllText(Path.Combine(backup, "notes.txt")) == "my project note" &&
            packs.Find(id, "theme.css", next.Theme.Version) != null, "Confirmed update publishes the new version and preserves extra project files");
        Directory.Move(Path.Combine(packs.Root, id), Path.Combine(packs.Root, ".rollback-" + id));
        check(packs.Refresh(force: true).Single().Version == next.Theme.Version, "Reload recovers a replaced folder after an interrupted install");
    }

    private static string Install(string root, string id, string name, string[] assets, string css)
    {
        var directory = Directory.CreateDirectory(Path.Combine(root, id)).FullName;
        File.WriteAllText(Path.Combine(directory, "theme.json"), JsonSerializer.Serialize(new {
            id, name, description = "Example theme", landscape = true, assets
        }), System.Text.Encoding.UTF8);
        File.WriteAllText(Path.Combine(directory, "theme.css"), css);
        return directory;
    }
}
