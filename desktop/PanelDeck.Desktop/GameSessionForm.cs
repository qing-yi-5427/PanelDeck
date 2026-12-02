namespace PanelDeck;

internal sealed class GameSessionForm : Form
{
    private readonly GameSessions sessions;
    private readonly UiButton record = UiTheme.Button("开始记录", primary: true);
    private readonly Label status = UiTheme.Label("", 10);
    private readonly ComboBox metric = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 150 };
    private readonly DataGridView table = new() {
        Dock = DockStyle.Fill, ReadOnly = true, VirtualMode = true, RowHeadersVisible = false,
        AllowUserToAddRows = false, AllowUserToDeleteRows = false, MultiSelect = false,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, SelectionMode = DataGridViewSelectionMode.FullRowSelect
    };
    private readonly Timeline timeline = new() { Dock = DockStyle.Fill };
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 2000 };
    private GameSession? session;
    private static readonly string[] Series = ["显示 FPS", "帧时间 (ms)", "1% Low · 30s", "GPU 负载 (%)", "GPU 温度 (°C)"];

    internal GameSessionForm(GameSessions sessions)
    {
        this.sessions = sessions;
        Text = "游戏会话回看 · 曜屏";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new(890, 530);
        MinimumSize = new(730, 420);
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new(16), ColumnCount = 1, RowCount = 3 };
        layout.RowStyles.Add(new(SizeType.AutoSize));
        layout.RowStyles.Add(new(SizeType.Absolute, 142));
        layout.RowStyles.Add(new(SizeType.Percent, 100));
        var tools = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true };
        status.Margin = new(8, 10, 0, 0);
        metric.Margin = new(4, 8, 4, 2);
        metric.Items.AddRange(Series);
        metric.SelectedIndexChanged += (_, _) => { timeline.Metric = metric.SelectedIndex; timeline.Invalidate(); };
        metric.SelectedIndex = 0;
        foreach (var heading in new[] { "时间" }.Concat(Series))
            table.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = heading, SortMode = DataGridViewColumnSortMode.NotSortable });
        table.CellValueNeeded += (_, e) => {
            if (session == null || (uint)e.RowIndex >= session.Samples.Length) return;
            var sample = session.Samples[e.RowIndex];
            e.Value = e.ColumnIndex == 0 ? LocalTime(sample.Time) : Value(sample, e.ColumnIndex - 1)?.ToString("0.#")
                ?? (e.ColumnIndex == 3 && sample.Warming ? "预热中" : "—");
        };
        table.CurrentCellChanged += (_, _) => { timeline.Selected = table.CurrentCell?.RowIndex ?? -1; timeline.Invalidate(); };
        timeline.Jump += row => { if (row >= 0 && row < table.RowCount) table.CurrentCell = table[0, row]; };
        record.Click += (_, _) => {
            try {
                if (sessions.Recording) sessions.Stop(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
                else sessions.Start(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
                RefreshSession();
            } catch (Exception ex) { status.Text = "记录操作失败：" + ex.Message; }
        };
        tools.Controls.AddRange([record, metric, status]);
        layout.Controls.Add(tools, 0, 0);
        layout.Controls.Add(timeline, 0, 1);
        layout.Controls.Add(table, 0, 2);
        Controls.Add(layout);
        timer.Tick += (_, _) => { if (sessions.Recording) RefreshSession(); };
        Shown += (_, _) => { RefreshSession(); timer.Start(); };
    }

    private static string LocalTime(long time) => DateTimeOffset.FromUnixTimeMilliseconds(time).ToLocalTime().ToString("HH:mm:ss");
    private static float? Value(GameSample sample, int metric) => metric switch {
        0 => sample.Fps, 1 => sample.FrameMs, 2 => sample.Low, 3 => sample.GpuLoad, _ => sample.GpuTemp
    };

    private void RefreshSession()
    {
        try { session = sessions.Read(); }
        catch (Exception ex) { status.Text = "上次会话读取失败：" + ex.Message; return; }
        bool active = sessions.Recording;
        record.Text = active ? "停止并保存" : "开始记录";
        int length = session?.Samples.Length ?? 0;
        status.Text = session == null ? "开始后保留最近 4 小时的采样。"
            : (active ? "正在记录" : "最近会话") + " · " + LocalTime(session.Started) + " · " + length + " 个采样点";
        table.RowCount = length;
        table.Invalidate();
        timeline.Samples = session?.Samples ?? [];
        timeline.Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) timer.Dispose();
        base.Dispose(disposing);
    }

    private sealed class Timeline : Control
    {
        internal GameSample[] Samples = [];
        internal int Metric, Selected = -1;
        internal event Action<int>? Jump;
        internal Timeline() { DoubleBuffered = true; BackColor = Color.White; }
        private Rectangle Area => new(48, 9, Math.Max(1, Width - 68), Math.Max(1, Height - 36));
        private long Span => Math.Max(1, Samples[^1].Time - Samples[0].Time);
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (Samples.Length == 0) return;
            var area = Area;
            long time = Samples[0].Time + (long)(Math.Clamp((e.X - area.Left) / (double)area.Width, 0, 1) * Span);
            int lo = 0, hi = Samples.Length - 1;
            while (lo < hi) { int mid = lo + (hi - lo) / 2; if (Samples[mid].Time < time) lo = mid + 1; else hi = mid; }
            if (lo > 0 && time - Samples[lo - 1].Time < Samples[lo].Time - time) lo--;
            Jump?.Invoke(lo);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var area = Area;
            using var axis = new Pen(UiTheme.Border);
            using var stroke = new Pen(UiTheme.Blue, 1.5f);
            g.DrawRectangle(axis, area);
            if (Samples.Length == 0) return;
            float peak = 0;
            foreach (var sample in Samples) if (Value(sample, Metric) is float v) peak = Math.Max(peak, v);
            peak = Math.Max(1, peak);
            g.DrawString(peak.ToString("0.#"), Font, Brushes.DimGray, 2, area.Top);
            g.DrawString("0", Font, Brushes.DimGray, 2, area.Bottom - Font.Height);
            g.DrawString(LocalTime(Samples[0].Time), Font, Brushes.DimGray, area.Left, area.Bottom + 2);
            g.DrawString(LocalTime(Samples[^1].Time), Font, Brushes.DimGray, Math.Max(area.Left, area.Right - 60), area.Bottom + 2);
            int X(long time) => area.Left + (int)((time - Samples[0].Time) * area.Width / Span);
            PointF? previous = null;
            long last = 0;
            foreach (var sample in Samples) {
                if (Value(sample, Metric) is not float val) { previous = null; continue; }
                var point = new PointF(X(sample.Time), area.Bottom - Math.Clamp(val / peak, 0, 1) * area.Height);
                if (previous.HasValue && sample.Time - last <= 15000) g.DrawLine(stroke, previous.Value, point);
                else g.FillEllipse(Brushes.SteelBlue, point.X - 1, point.Y - 1, 3, 3);
                last = sample.Time;
                previous = point;
            }
            if ((uint)Selected < (uint)Samples.Length) {
                using var cursor = new Pen(UiTheme.Purple) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash };
                int x = X(Samples[Selected].Time); g.DrawLine(cursor, x, area.Top, x, area.Bottom);
            }
        }
    }
}
