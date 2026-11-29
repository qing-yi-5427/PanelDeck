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
            try { Exercise(check); completion.SetResult(); }
            catch (Exception error) { completion.SetException(error); }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task;
    }

    private static void Exercise(Action<bool, string> check)
    {
        using var port = new TcpListener(IPAddress.Loopback, 0);
        port.Start();
        var config = new Settings { ListenAddress = "127.0.0.1", Port = ((IPEndPoint)port.LocalEndpoint).Port, PanelTheme = "classic" };
        port.Stop();
        string? saved = null;
        using var controller = new Controller(config, persist: settings => saved = settings.PanelTheme,
            configureAutomatic: _ => Task.CompletedTask, automaticReady: () => true, registerStartup: _ => { });
        using var form = new MainForm(controller, preview: true, visiblePreview: true) { Opacity = 0, ShowInTaskbar = false };
        form.Show();
        nint handle = form.Handle;
        T Find<T>(string text) where T : Control => Descendants(form).OfType<T>().Single(c => c.Visible && c.Text == text);
        SettingsView Open(string button) {
            Find<Button>(button).PerformClick();
            return Descendants(form).OfType<SettingsView>().Single();
        }

        var first = Open("设置与配对");
        Find<Button>("生成配对码").PerformClick();
        check(controller.Pairing.IsActive, "Pairing opens inside the main window");
        Find<Button>("面板外观").PerformClick();
        var choices = Descendants(first).OfType<ThemeTile>().ToArray();
        check(choices.Length == PanelThemes.All.Length && choices.Single(t => t.Checked).ThemeId == "classic", "Thumbnail gallery selects the saved theme");
        choices.Single(t => t.ThemeId == "studio").Checked = true;
        first.BackButton.PerformClick();
        check(first.IsDisposed && !controller.Pairing.IsActive && saved == null, "Cancel discards the draft and invalidates the pairing code");
        var next = Open("连接手机");
        Find<Button>("面板外观").PerformClick();
        var tile = Descendants(next).OfType<ThemeTile>().Single(t => t.ThemeId == "studio");
        check(!tile.Checked && next.FindForm() == form && form.Handle == handle, "Both settings entries reuse the same main window");
        tile.Checked = true;
        next.SaveButton.PerformClick();
        var deadline = Environment.TickCount64 + 8000;
        while (!next.IsDisposed && Environment.TickCount64 < deadline) { Application.DoEvents(); Thread.Sleep(10); }
        check(next.IsDisposed && saved == "studio" && controller.Settings.PanelTheme == "studio", "Saving a thumbnail choice persists it and returns to overview");
        var again = Open("设置与配对");
        check(Descendants(again).OfType<ThemeTile>().Single(t => t.Checked).ThemeId == "studio", "Reopening settings restores the saved thumbnail");
        Find<Button>("← 返回概览").PerformClick();
        check(again.IsDisposed && form.Handle == handle, "Back keeps the dashboard window and closes settings");
    }

    private static IEnumerable<Control> Descendants(Control root)
    {
        foreach (Control child in root.Controls) {
            yield return child;
            foreach (var control in Descendants(child)) yield return control;
        }
    }
}
