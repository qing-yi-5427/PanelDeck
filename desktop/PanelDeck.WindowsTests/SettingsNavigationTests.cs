using System.Net;
using System.Net.Sockets;
using PanelDeck;
using System.Windows.Forms;

internal static class SettingsNavigationTests
{
    internal static Task Run(Action<bool, string> check)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() => {
            try {
                var temp = Directory.CreateTempSubdirectory("PanelDeck-SettingsThemes-");
                try { Exercise(check, temp.FullName); }
                finally { temp.Delete(recursive: true); }
                completion.SetResult();
            }
            catch (Exception error) { completion.SetException(error); }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task;
    }

    private static void Exercise(Action<bool, string> check, string themeRoot)
    {
        using var port = new TcpListener(IPAddress.Loopback, 0);
        port.Start();
        var config = new Settings { ListenAddress = "127.0.0.1", Port = ((IPEndPoint)port.LocalEndpoint).Port, PanelTheme = "classic",
            SampleSeconds = 7, ScreenOnDelaySeconds = 19 };
        port.Stop();
        string? saved = null;
        using var controller = new Controller(config, persist: settings => saved = settings.PanelTheme,
            configureAutomatic: _ => Task.CompletedTask, automaticReady: () => true, registerStartup: _ => { },
            themePacks: new ThemePacks(themeRoot));
        using var form = new MainForm(controller, preview: true, visiblePreview: true) { Opacity = 0, ShowInTaskbar = false };
        form.Show();
        nint handle = form.Handle;
        T Find<T>(string text) where T : Control => Descendants(form).OfType<T>().Single(c => c.Visible && c.Text == text);
        var tabs = Descendants(form).OfType<DashboardNavigation>().Single();
        check(tabs.Overview.Checked && tabs.Settings.Visible && tabs.Overview.Parent == tabs.Settings.Parent, "Overview and settings share the title bar");
        tabs.Settings.PerformClick();
        SettingsView Current() => Descendants(form).OfType<SettingsView>().Single(view => view.Visible);
        var first = Current();
        check(!Descendants(first).OfType<ThemeTile>().Any(), "Opening the pairing tab skips the theme gallery");
        Find<Button>("生成配对码").PerformClick();
        check(controller.Pairing.IsActive, "Pairing opens inside the main window");
        Find<Button>("面板外观").PerformClick();
        var choices = Descendants(first).OfType<ThemeTile>().ToArray();
        check(choices.Length == PanelThemes.All.Length && choices.Single(t => t.Checked).ThemeId == "classic", "Thumbnail gallery selects the saved theme");
        choices.Single(t => t.ThemeId == "studio").Checked = true;
        tabs.Overview.PerformClick();
        check(!controller.Pairing.IsActive && saved == null, "Switching tabs closes pairing without saving");
        tabs.Settings.PerformClick();
        check(Current() == first && first.SelectedSection == 1 && choices.Single(t => t.Checked).ThemeId == "studio", "Returning to settings keeps the same gallery and draft");
        Find<Button>("放弃修改").PerformClick();
        var next = Current();
        check(first.IsDisposed && next.SelectedSection == 1 && Descendants(next).OfType<ThemeTile>().Single(t => t.Checked).ThemeId == "classic", "Discard restores the saved theme in the current section");
        tabs.Overview.PerformClick();
        Find<Button>("连接手机").PerformClick();
        check(Current() == next && next.SelectedSection == 0 && form.Handle == handle, "Phone shortcut opens pairing in the same tab");
        Find<Button>("面板外观").PerformClick();
        Descendants(next).OfType<ThemeTile>().Single(t => t.ThemeId == "studio").Checked = true;
        next.SaveButton.PerformClick();
        var deadline = Environment.TickCount64 + 8000;
        while (!next.IsDisposed && Environment.TickCount64 < deadline) { Application.DoEvents(); Thread.Sleep(10); }
        check(next.IsDisposed && saved == "studio" && Current().SelectedSection == 1 && controller.Settings.Port == config.Port
            && controller.Settings.SampleSeconds == 7 && controller.Settings.ScreenOnDelaySeconds == 19 && controller.Settings.Token == config.Token,
            "Saving stays in the settings tab and preserves untouched values");
        tabs.Overview.PerformClick();
        var themeDir = Directory.CreateDirectory(Path.Combine(themeRoot, "example")).FullName;
        File.WriteAllText(Path.Combine(themeDir, "theme.json"),
            """{"id":"example","name":"Custom sample","description":"External theme","landscape":true,"assets":[]}""");
        var css = Path.Combine(themeDir, "theme.css");
        File.WriteAllText(css, "body[data-theme=example]{color:white}");
        tabs.Settings.PerformClick();
        check(Find<Button>("打开主题文件夹 ↗").Visible &&
            Descendants(Current()).OfType<ThemeTile>().Count() == PanelThemes.All.Length + 1,
            "Reopening appearance discovers external packs and retains the built-in gallery");
        var reopenedTiles = Descendants(Current()).OfType<ThemeTile>().ToArray();
        var gallery = (TableLayoutPanel)reopenedTiles[0].Parent!;
        var expectedRowHeight = (154 * gallery.DeviceDpi + 48) / 96;
        check(gallery.RowStyles.Cast<RowStyle>().All(row => Math.Abs(row.Height - expectedRowHeight) <= 1) &&
            reopenedTiles.All(tile => Math.Abs(tile.Height + tile.Margin.Vertical - expectedRowHeight) <= 1),
            $"Rebuilt built-in and external tiles use the same {gallery.DeviceDpi} DPI row height");
        Descendants(Current()).OfType<ThemeTile>().Single(t => t.ThemeId == "example").Checked = true;
        check(controller.PreviewUrl("example").Contains("theme=example", StringComparison.Ordinal), "Installed external pack can be previewed");
        tabs.Overview.PerformClick();
        File.Delete(css);
        tabs.Settings.PerformClick();
        check(Descendants(Current()).OfType<ThemeTile>().All(t => t.ThemeId != "example") &&
            Descendants(Current()).OfType<ThemeTile>().Single(t => t.Checked).ThemeId == "studio",
            "Removing a draft external theme restores the saved selection");
    }

    private static IEnumerable<Control> Descendants(Control root)
    {
        foreach (Control child in root.Controls) {
            yield return child;
            foreach (var control in Descendants(child)) yield return control;
        }
    }
}
