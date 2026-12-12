using Microsoft.Win32;

namespace PanelDeck;
public static class StartupRegistration
{
    internal static string LoginCommand(string directory) =>
        "\"" + Path.Combine(directory, "PanelDeck.exe") + "\" --login";

    public static void Set(bool enabled) {
        using var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
        if (enabled) key.SetValue("PanelDeck", LoginCommand(AppContext.BaseDirectory));
        else key.DeleteValue("PanelDeck", false);
    }
}
