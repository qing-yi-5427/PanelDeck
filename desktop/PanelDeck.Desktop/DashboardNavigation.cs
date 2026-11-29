using System.Drawing.Drawing2D;

namespace PanelDeck;

internal sealed class DashboardNavigation : Panel
{
    private static readonly Color Track = Color.FromArgb(229, 234, 242);
    internal RadioButton Overview { get; } = new NavigationTab("概览", true);
    internal RadioButton Settings { get; } = new NavigationTab("设置与配对", false);

    internal DashboardNavigation() {
        AccessibleRole = AccessibleRole.PageTabList;
        AccessibleName = "主导航";
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Controls.AddRange([Overview, Settings]);
        Overview.Checked = true;
    }

    protected override void OnLayout(LayoutEventArgs e) {
        base.OnLayout(e);
        if (Overview == null || Settings == null || Height < 8) return;
        int pad = Math.Max(2, Height / 12);
        int available = ClientSize.Width - pad * 2;
        int first = available * 4 / 10;
        Overview.SetBounds(pad, pad, first, Height - 2 * pad);
        Settings.SetBounds(pad + first, pad, available - first, Height - 2 * pad);
    }

    protected override void OnPaint(PaintEventArgs e) {
        PaintTrack(e.Graphics, ClientRectangle);
    }

    private static void PaintTrack(Graphics graphics, Rectangle bounds) {
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var outline = UiTheme.Round(new RectangleF(bounds.X, bounds.Y, bounds.Width - 1, bounds.Height - 1), bounds.Height * .35f);
        using var fill = new SolidBrush(Track);
        graphics.FillPath(fill, outline);
    }

    private sealed class NavigationTab : RadioButton
    {
        private readonly bool overview;
        private bool hover;
        internal NavigationTab(string title, bool overview) {
            this.overview = overview;
            Text = AccessibleName = title;
            AccessibleRole = AccessibleRole.PageTab;
            Appearance = Appearance.Button;
            AutoCheck = false;
            TabStop = false;
            Cursor = Cursors.Hand;
            AutoSize = false;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }
        protected override void OnCheckedChanged(EventArgs e) { base.OnCheckedChanged(e); TabStop = Checked; Invalidate(); }
        protected override void OnPaint(PaintEventArgs e) {
            var g = e.Graphics;
            g.Clear(Parent?.BackColor ?? UiTheme.Background);
            if (Parent != null) PaintTrack(g, new Rectangle(-Left, -Top, Parent.Width, Parent.Height));
            float scale = DeviceDpi / 96f;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (Checked || hover || (Focused && ShowFocusCues)) {
                using var face = UiTheme.Round(new RectangleF(.5f * scale, .5f * scale, Width - scale, Height - 1.5f * scale), 8 * scale);
                using var fill = new SolidBrush(Checked ? Color.White : Color.FromArgb(239, 243, 249));
                g.FillPath(fill, face);
                using var border = new Pen(Focused && ShowFocusCues ? UiTheme.Blue : Color.FromArgb(213, 220, 230), scale);
                g.DrawPath(border, face);
            }
            var color = Checked ? Color.FromArgb(27, 81, 174) : Color.FromArgb(77, 91, 111);
            using var font = new Font(Font.FontFamily, 13 * scale, Checked ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
            var flags = TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine;
            int textWidth = TextRenderer.MeasureText(g, Text, font, Size.Empty, flags).Width;
            float x = (Width - textWidth - 21 * scale) / 2;
            var transform = g.Save();
            g.TranslateTransform(x, (Height - 14 * scale) / 2);
            g.ScaleTransform(scale, scale);
            using var pen = new Pen(color, 1.45f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            if (overview) {
                foreach (int left in new[] { 1, 8 })
                    foreach (int top in new[] { 1, 8 }) g.DrawRectangle(pen, left, top, 5, 5);
            } else {
                g.DrawLine(pen, 1, 4, 4, 4); g.DrawEllipse(pen, 4, 2, 4, 4); g.DrawLine(pen, 8, 4, 13, 4);
                g.DrawLine(pen, 1, 10, 7, 10); g.DrawEllipse(pen, 7, 8, 4, 4); g.DrawLine(pen, 11, 10, 13, 10);
            }
            g.Restore(transform);
            TextRenderer.DrawText(g, Text, font, new Rectangle((int)(x + 21 * scale), 0, textWidth + 1, Height), color, flags);
        }
    }
}
