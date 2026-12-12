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
        void WaitFor(Func<bool> ready) {
            long until = Environment.TickCount64 + 4000;
            while (!ready() && Environment.TickCount64 < until) { Application.DoEvents(); Thread.Sleep(10); }
        }
        var reading = new Snapshot(1000, "fixture", new("on", ""), "CPU", "GPU",
            new() { ["cpuLoad"] = new("CPU", "%", 62, "fixture") }, null);
        bool HasLoad() => Descendants(form).OfType<Label>().Any(label => label.Text == "62%");
        form.ApplySnapshot(reading, true, 70, false, 11000);
        check(HasLoad(), "A fresh desktop sample displays its CPU load");
        form.ApplySnapshot(reading, true, 70, false, 24000);
        check(!HasLoad(), "The same desktop snapshot clears its readouts when it ages out");
        form.ApplySnapshot(reading with { Screen = new("off", "") }, true, 70, false, 24000);
        check(HasLoad(), "Healthy slow sampling during screen-off keeps the reading");
        form.ApplySnapshot(reading with { Timestamp = 24000 }, true, 70, false, 24000);
        check(HasLoad(), "Desktop telemetry recovers when a new sample arrives");
        var tabs = Descendants(form).OfType<DashboardNavigation>().Single();
        check(tabs.Overview.Checked && tabs.Settings.Visible && tabs.Overview.Parent == tabs.Settings.Parent, "Overview and settings share the title bar");
        tabs.Settings.PerformClick();
        SettingsView Current() => Descendants(form).OfType<SettingsView>().Single(view => view.Visible);
        var first = Current();
        var normalSize = form.Size;
        form.Size = form.MinimumSize;
        Application.DoEvents();
        var saveBounds = form.RectangleToClient(first.SaveButton.RectangleToScreen(first.SaveButton.ClientRectangle));
        check(form.ClientRectangle.Contains(saveBounds) && form.MinimumSize.Height <= form.DeviceDpi * 625 / 96,
            "The settings footer remains reachable in the reduced-height window");
        form.Size = normalSize;
        var setup = Find<Button>("允许局域网连接…");
        var portInput = Descendants(first).OfType<NumericUpDown>().Single(n => n.Maximum == 65535);
        portInput.Value = config.Port == 65535 ? config.Port - 1 : config.Port + 1;
        check(!setup.Enabled, "Draft ports cannot change the firewall rule");
        portInput.Value = config.Port;
        check(setup.Enabled, "Saved port enables explicit firewall configuration");
        check(!Descendants(first).OfType<ThemeTile>().Any(), "Opening the pairing tab skips the theme gallery");
        Find<Button>("生成配对码").PerformClick();
        var qr = Descendants(first).OfType<PictureBox>().Single(p => p.AccessibleName == "手机配对二维码");
        WaitFor(() => qr.Image != null);
        check(qr.Visible && qr.Image?.Width > 100, "Choosing a local address and opening pairing renders a scannable image");
        check(controller.Pairing.IsActive, "Pairing opens inside the main window");
        Find<Button>("面板外观").PerformClick();
        var choices = Descendants(first).OfType<ThemeTile>().ToArray();
        check(Find<Button>("横屏预览 ↗").PointToScreen(System.Drawing.Point.Empty).Y < choices[0].PointToScreen(System.Drawing.Point.Empty).Y,
            "Theme preview actions appear before the gallery");
        check(choices.Length == PanelThemes.All.Length && choices.Single(t => t.Checked).ThemeId == "classic", "Thumbnail gallery selects the saved theme");
        choices.Single(t => t.ThemeId == "studio").Checked = true;
        Find<Button>("☆ 收藏").PerformClick();
        check(Find<Button>("★ 已收藏").Visible && config.FavoriteThemes.Length == 0,
            "Favorites are local drafts until save");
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
        Find<Button>("☆ 收藏").PerformClick();
        next.SaveButton.PerformClick();
        var deadline = Environment.TickCount64 + 8000;
        while (!next.IsDisposed && Environment.TickCount64 < deadline) { Application.DoEvents(); Thread.Sleep(10); }
        check(controller.Settings.FavoriteThemes.Contains("studio") && controller.Settings.RecentThemes[0] == "studio",
            "Saving remembers the starred theme and most recent selection");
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
        WaitFor(() => Descendants(Current()).OfType<ThemeTile>().Any(t => t.ThemeId == "example"));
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
        WaitFor(() => Descendants(Current()).OfType<ThemeTile>().All(t => t.ThemeId != "example"));
        check(Descendants(Current()).OfType<ThemeTile>().All(t => t.ThemeId != "example") &&
            Descendants(Current()).OfType<ThemeTile>().Single(t => t.Checked).ThemeId == "studio",
            "Removing a draft external theme restores the saved selection");
        // Exercise the actual asynchronous history controls using synthetic data only.
        var game = new GameSessions(Path.Combine(themeRoot,"replay.json"));
        long started = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()-3000;
        game.Start(started);
        game.Append(started+1000,new HardwareFrame(started+1000,"CPU","GPU",new() {
            ["gameFps"] = new("FPS","FPS",90,"synthetic")
        },[],null));
        game.Stop(started+2000);
        using var replay = new GameSessionForm(game) { Opacity = 0, ShowInTaskbar = false };
        replay.Show();
        var list = Descendants(replay).OfType<DataGridView>().Single();
        var selection = Descendants(replay).OfType<Button>().Single(b => b.AccessibleName=="回放历史");
        var keep = Descendants(replay).OfType<Button>().Single(b => b.Text=="保留这次");
        WaitFor(() => list.RowCount==1 && keep.Enabled);
        check(list.RowCount==1 && list[1,0].Value?.ToString()=="90" && selection.Text.Contains("02秒") && keep.Enabled,
            "Replay picker opens the latest saved game and resolves its virtual row");
        keep.PerformClick();
        WaitFor(() => keep.Text=="取消保留" && keep.Enabled);
        check(selection.Text.Contains('★') && game.History().Single().Pinned, "Pinning preserves the selected game and refreshes the menu");
        var record = Descendants(replay).OfType<Button>().Single(b => b.Text=="开始记录");
        record.PerformClick();
        check(game.Recording && !selection.Enabled && !keep.Enabled, "Recording locks replay selection and pin actions");
        record.PerformClick();
        WaitFor(() => record.Enabled && selection.Enabled);
        check(!game.Recording && list.RowCount==1 && selection.Text.Contains('★'), "Empty UI recording returns to the same pinned replay");
    }

    private static IEnumerable<Control> Descendants(Control root)
    {
        foreach (Control child in root.Controls) {
            yield return child;
            foreach (var control in Descendants(child)) yield return control;
        }
    }
}
