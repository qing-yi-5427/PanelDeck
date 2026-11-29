using System.Drawing.Drawing2D;

namespace PanelDeck;

internal sealed class ThemeTile : RadioButton
{
    private readonly Bitmap? thumbnail;
    private readonly string title, subtitle;
    internal string ThemeId { get; }

    internal ThemeTile(PanelThemeOption theme)
    {
        ThemeId = theme.Id;
        Text = AccessibleName = theme.Name;
        AccessibleDescription = theme.Description;
        var name = theme.Name.Split(" · ", 2);
        title = name[0];
        subtitle = name.Length == 2 ? name[1] : "";
        if (PanelThemes.IsKnown(theme.Id)) {
            using var stream = typeof(ThemeTile).Assembly.GetManifestResourceStream($"PanelDeck.Themes.{theme.Id}.png")
                ?? throw new InvalidOperationException($"缺少主题预览图 {theme.Id}");
            using var image = Image.FromStream(stream);
            thumbnail = new Bitmap(image);
        } else if (subtitle.Length == 0) subtitle = "外置主题";
        Appearance = Appearance.Button;
        Cursor = Cursors.Hand;
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        int Px(int value) => LogicalToDeviceUnits(value);
        var g = e.Graphics;
        var bounds = Rectangle.Inflate(ClientRectangle, -Px(2), -Px(2));
        if (bounds.Width < Px(30) || bounds.Height < Px(30)) return;
        g.Clear(UiTheme.Background);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var outline = UiTheme.Round(bounds, Px(10));
        using var fill = new SolidBrush(Checked ? Color.FromArgb(238, 245, 255) : Color.White);
        using var stroke = new Pen(Checked ? UiTheme.Blue : Color.FromArgb(207, 215, 225), Px(Checked ? 2 : 1));
        g.FillPath(fill, outline);
        g.DrawPath(stroke, outline);
        int height = bounds.Height - Px(18);
        int left = bounds.Left + Px(12);
        if (thumbnail != null) {
            int width = height * thumbnail.Width / thumbnail.Height;
            var picture = new Rectangle(bounds.Left + Px(9), bounds.Top + Px(9), width, height);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(thumbnail, picture);
            left = picture.Right + Px(9);
        }
        int labelHeight = Px(23);
        int textHeight = subtitle.Length == 0 ? labelHeight : labelHeight + Px(25);
        var label = new Rectangle(left, bounds.Top + (bounds.Height - textHeight) / 2, Math.Max(1, bounds.Right - left - Px(5)), labelHeight);
        const TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
        TextRenderer.DrawText(g, title, Font, label, Checked ? UiTheme.Blue : UiTheme.Ink, flags);
        if (subtitle.Length > 0) {
            label.Y += Px(25);
            TextRenderer.DrawText(g, subtitle, Font, label, UiTheme.Muted, flags);
        }
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(bounds, -Px(4), -Px(4)));
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) thumbnail?.Dispose();
        base.Dispose(disposing);
    }
}
