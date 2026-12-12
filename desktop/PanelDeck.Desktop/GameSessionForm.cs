namespace PanelDeck;

internal sealed class GameSessionForm : BorderlessForm
{
    private readonly GameSessions sessions;
    private readonly UiButton record = UiTheme.Button("开始记录", primary: true);
    private readonly Label status = UiTheme.Label("", 10);
    private readonly Label notice = UiTheme.Label("", 9, UiTheme.Muted);
    private readonly Func<string?>? fpsReason;
    private bool emptyRecording;
    private readonly UiButton history = UiTheme.Button("尚无历史记录");
    private readonly ContextMenuStrip historyMenu = new(), metricMenu = new();
    private GameReplay[] choices = [];
    private GameReplay? selectedReplay;
    private readonly UiButton pin = UiTheme.Button("保留这次");
    private bool busy;
    private int readRequest;
    private readonly UiButton metric = UiTheme.Button(Series[0] + "  ▾");
    private readonly DataGridView table = new() {
        Dock = DockStyle.Fill, ReadOnly = true, VirtualMode = true, RowHeadersVisible = false,
        AllowUserToAddRows = false, AllowUserToDeleteRows = false, MultiSelect = false,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize, BackgroundColor = Color.White, BorderStyle = BorderStyle.None
    };
    private readonly Timeline timeline = new() { Dock = DockStyle.Fill };
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 2000 };
    private GameSession? session;
    private static readonly string[] Series = ["显示 FPS", "帧时间 (ms)", "1% Low · 30s", "GPU 负载 (%)", "GPU 温度 (°C)"];

    internal GameSessionForm(GameSessions sessions, Action? startRecording = null, Func<string?>? fpsReason = null)
    {
        SuspendLayout();
        this.sessions = sessions;
        this.fpsReason = fpsReason;
        Text = "游戏会话回看 · 曜屏";
        Icon = AppIcon.Value;
        Font = UiTheme.Font(10); AutoScaleMode = AutoScaleMode.None;
        BackColor = UiTheme.Background; ForeColor = UiTheme.Ink;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new(920, 600);
        MinimumSize = new(760, 510);
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new(16), ColumnCount = 1, RowCount = 5 };
        layout.RowStyles.Add(new(SizeType.AutoSize));
        layout.RowStyles.Add(new(SizeType.AutoSize));
        layout.RowStyles.Add(new(SizeType.AutoSize));
        layout.RowStyles.Add(new(SizeType.Absolute, 142));
        layout.RowStyles.Add(new(SizeType.Percent, 100));
        var tools = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true };
        status.Margin = new(8, 10, 0, 0);
        metric.Width = 160;
        metric.AccessibleName = "时间线指标";
        metric.Click += (_,_) => metricMenu.Show(metric,0,metric.Height);
        for (int i = 0; i < Series.Length; i++) {
            int index = i;
            var item = new ToolStripMenuItem(Series[i]) { Checked = i == 0 };
            item.Click += (_,_) => {
                foreach (ToolStripMenuItem entry in metricMenu.Items) entry.Checked = entry == item;
                metric.Text = Series[index] + "  ▾";
                timeline.Metric = index; timeline.Invalidate();
            };
            metricMenu.Items.Add(item);
        }
        foreach (var heading in new[] { "时间", "显示 FPS", "帧时 ms", "1% Low", "GPU %", "温度 °C" })
            table.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = heading, SortMode = DataGridViewColumnSortMode.NotSortable });
        table.EnableHeadersVisualStyles = false;
        table.GridColor = UiTheme.Border;
        table.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        table.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        table.ColumnHeadersDefaultCellStyle.BackColor = table.ColumnHeadersDefaultCellStyle.SelectionBackColor = UiTheme.Sidebar;
        table.ColumnHeadersDefaultCellStyle.ForeColor = UiTheme.Muted;
        table.ColumnHeadersDefaultCellStyle.Padding = new Padding(0,6,0,6);
        table.DefaultCellStyle.SelectionBackColor = Color.FromArgb(223,235,255);
        table.DefaultCellStyle.SelectionForeColor = Color.FromArgb(20,65,141);
        table.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(250,251,253);
        table.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        table.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        table.RowTemplate.Height = Font.Height + 10;
        for (int i = 0; i < Series.Length; i++) table.Columns[i + 1].ToolTipText = Series[i];
        table.CellValueNeeded += (_, e) => {
            if (session == null || (uint)e.RowIndex >= session.Samples.Length) return;
            var sample = session.Samples[e.RowIndex];
            e.Value = e.ColumnIndex == 0 ? LocalTime(sample.Time) : Value(sample, e.ColumnIndex - 1)?.ToString("0.#")
                ?? (e.ColumnIndex == 3 && sample.Warming ? "预热中" : "—");
        };
        table.CurrentCellChanged += (_, _) => { timeline.Selected = table.CurrentCell?.RowIndex ?? -1; timeline.Invalidate(); };
        timeline.Jump += row => { if (row >= 0 && row < table.RowCount) table.CurrentCell = table[0, row]; };
        var browse = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true };
        history.Width = 344; history.AccessibleName = "回放历史";
        history.Click += (_,_) => historyMenu.Show(history,0,history.Height);
        browse.Padding = new(0,5,0,0);
        pin.Width = 120;
        var capacity = UiTheme.Label("最近 5 次  ·  可额外保留 1 次", 9, UiTheme.Muted);
        capacity.Margin = new(8,10,0,0);
        browse.Controls.AddRange([history,pin,capacity]);
        pin.Click += async (_,_) => {
            if (busy || selectedReplay is not GameReplay entry) return;
            bool replaces = !entry.Pinned && choices.Any(x => x.Pinned);
            if ((replaces || entry.Pinned) && MessageBox.Show(this,
                replaces ? "改为保留这次会话？原先保留的会话如果超出最近 5 次，将不再可用。" :
                    "取消保留后，超出最近 5 次的会话将不再可用。继续吗？",
                "回放历史", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            await Change(() => sessions.TogglePin(entry), entry);
        };
        record.Click += async (_, _) => {
            if (busy) return;
            try {
                if (sessions.Recording) await Change(() => emptyRecording = !sessions.Stop(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()));
                else {
                    emptyRecording = false;
                    if (startRecording != null) startRecording();
                    else sessions.Start(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
                    RefreshSession();
                }
            } catch (Exception ex) { status.Text = "记录操作失败：" + ex.Message; }
        };
        tools.Controls.AddRange([record, metric, status]);
        layout.Controls.Add(tools, 0, 0);
        notice.Margin = new(4, 5, 0, 10);
        layout.Controls.Add(browse, 0, 1);
        layout.Controls.Add(notice, 0, 2);
        layout.Controls.Add(timeline, 0, 3);
        layout.Controls.Add(table, 0, 4);
        Controls.Add(layout);
        InstallChrome(layout, new Panel { Visible = false });
        AutoScaleMode = AutoScaleMode.Dpi; AutoScaleDimensions = new SizeF(96, 96);
        ResumeLayout(true);
        timer.Tick += (_, _) => { if (!busy && sessions.Recording) RefreshSession(); };
        Shown += async (_, _) => {
            if (sessions.Recording) RefreshSession();
            else await Change(null);
            if (!IsDisposed) timer.Start();
        };
    }

    private async Task Change(Action? change, GameReplay? preferred = null)
    {
        busy = true; readRequest++;
        record.Enabled = pin.Enabled = history.Enabled = false;
        try {
            var entries = await Task.Run(() => { change?.Invoke(); return sessions.History(); });
            if (IsDisposed) return;
            SetChoices(entries,preferred);
            await LoadReplay();
        } catch (Exception ex) {
            if (!IsDisposed) status.Text = "回放操作失败：" + ex.Message;
        } finally {
            busy = false;
            if (!IsDisposed) {
                record.Enabled = true;
                history.Enabled = pin.Enabled = !sessions.Recording && selectedReplay != null;
            }
        }
    }

    private void SetChoices(GameReplay[] entries,GameReplay? preferred)
    {
        choices = entries;
        selectedReplay = entries.FirstOrDefault(x => x.Started == preferred?.Started && x.Ended == preferred?.Ended)
            ?? entries.FirstOrDefault();
        foreach (var old in historyMenu.Items.Cast<ToolStripItem>().ToArray()) old.Dispose();
        historyMenu.Items.Clear();
        foreach (var choice in choices) {
            var item = new ToolStripMenuItem(choice.ToString()) { Checked = choice == selectedReplay };
            item.Click += async (_,_) => {
                if (busy || sessions.Recording) return;
                selectedReplay = choice;
                foreach (ToolStripMenuItem entry in historyMenu.Items) entry.Checked = entry == item;
                await LoadReplay();
            };
            historyMenu.Items.Add(item);
        }
    }

    private async Task LoadReplay()
    {
        int request = ++readRequest;
        var entry = selectedReplay;
        history.Text = entry == null ? "尚无历史记录" : entry + "  ▾";
        pin.Text = entry?.Pinned == true ? "取消保留" : "保留这次";
        try {
            var replay = entry == null ? null : await Task.Run(() => sessions.Read(entry));
            if (request != readRequest || IsDisposed) return;
            session = replay;
            RefreshSession();
            if (table.RowCount > 0) table.CurrentCell = table[0,0];
        } catch (Exception ex) {
            if (request != readRequest || IsDisposed) return;
            session = null;
            RefreshSession();
            status.Text = "无法读取此记录：" + ex.Message;
        }
    }

    private static string LocalTime(long time) => DateTimeOffset.FromUnixTimeMilliseconds(time).ToLocalTime().ToString("HH:mm:ss");
    internal void Preview(GameSession sample)
    {
        SetChoices([new GameReplay(sample.Started,sample.Ended,sample.Interrupted,false,"")],null);
        session = sample; RefreshSession();
    }
    private static float? Value(GameSample sample, int metric) => metric switch {
        0 => sample.Fps, 1 => sample.FrameMs, 2 => sample.Low, 3 => sample.GpuLoad, _ => sample.GpuTemp
    };

    private void RefreshSession()
    {
        bool active = sessions.Recording;
        if (active) { readRequest++; session = sessions.Read(); }
        history.Enabled = pin.Enabled = !active && !busy && selectedReplay != null;
        history.Text = active ? "正在记录，停止后可切换回放" : selectedReplay == null ? "尚无历史记录" : selectedReplay + "  ▾";
        record.Text = active ? "停止并保存" : "开始记录";
        int length = session?.Samples.Length ?? 0;
        status.Text = session == null ? "开始后保留最近 4 小时的采样。"
            : (active ? "正在记录" : session.Interrupted ? "中断恢复" : "会话回放") + " · " + LocalTime(session.Started) + " · " + length + " 个采样点";
        notice.Text = emptyRecording ? "本次未取得有效读数，未覆盖上次回放。"
            : sessions.RecoveryNotice != null ? sessions.RecoveryNotice
            : active && fpsReason?.Invoke() is string reason ? "帧率暂不可用 · " + reason + "。仍会记录可用的 GPU 读数。"
            : active ? "关闭此窗口后继续记录。点击时间线可定位到对应采样。"
            : "点击曲线定位读数。断开处为采样缺口，1% Low 需连续 30 秒的帧数据。";
        table.RowCount = length;
        table.Invalidate();
        timeline.Samples = session?.Samples ?? [];
        timeline.Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { timer.Dispose(); historyMenu.Dispose(); metricMenu.Dispose(); }
        base.Dispose(disposing);
    }

    private sealed class Timeline : Control
    {
        internal GameSample[] Samples = [];
        internal int Metric, Selected = -1;
        internal event Action<int>? Jump;
        internal Timeline() { DoubleBuffered = true; BackColor = Color.White; ResizeRedraw = true; Cursor = Cursors.Cross; }
        private int Px(int value) => (value * DeviceDpi + 48) / 96;
        private Rectangle Area => new(Px(62), Px(9), Math.Max(1, Width - Px(84)), Math.Max(1, Height - Px(36)));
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
            using var stroke = new Pen(UiTheme.Blue, Px(2)) { LineJoin = System.Drawing.Drawing2D.LineJoin.Round };
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.DrawRectangle(axis, area);
            if (Samples.Length == 0) {
                TextRenderer.DrawText(g, "开始记录后，这里会显示各项读数随时间的变化。", Font, area, UiTheme.Muted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
                return;
            }
            float peak = 0;
            foreach (var sample in Samples) if (Value(sample, Metric) is float v) peak = Math.Max(peak, v);
            peak = Math.Max(1, MathF.Ceiling(peak*1.08f));
            for (int row=1; row<=3; row++) {
                int y = area.Top + row * area.Height/4;
                g.DrawLine(axis, area.Left, y, area.Right, y);
            }
            g.DrawString(peak.ToString("0.#"), Font, Brushes.DimGray, 2, area.Top);
            g.DrawString("0", Font, Brushes.DimGray, 2, area.Bottom - Font.Height);
            g.DrawString(LocalTime(Samples[0].Time), Font, Brushes.DimGray, area.Left, area.Bottom + 2);
            string lastTime = LocalTime(Samples[^1].Time);
            g.DrawString(lastTime, Font, Brushes.DimGray, Math.Max(area.Left, area.Right - g.MeasureString(lastTime, Font).Width), area.Bottom + 2);
            int X(long time) => area.Left + (int)((time - Samples[0].Time) * area.Width / Span);
            // Draw each uninterrupted run in one GDI+ call and preserve real gaps.
            var points = System.Buffers.ArrayPool<PointF>.Shared.Rent(Samples.Length);
            int count = 0;
            void FlushRun() {
                if (count > 1) g.DrawLines(stroke, points.AsSpan(0, count));
                else if (count == 1) g.FillEllipse(Brushes.SteelBlue, points[0].X - 1, points[0].Y - 1, 3, 3);
                count = 0;
            }
            long last = 0;
            try {
                foreach (var sample in Samples) {
                    if (Value(sample, Metric) is not float val) { FlushRun(); continue; }
                    if (count > 0 && sample.Time - last > 15000) FlushRun();
                    points[count++] = new(X(sample.Time), area.Bottom - Math.Clamp(val / peak, 0, 1) * area.Height);
                    last = sample.Time;
                }
                FlushRun();
            } finally { System.Buffers.ArrayPool<PointF>.Shared.Return(points); }
            if ((uint)Selected < (uint)Samples.Length) {
                using var cursor = new Pen(UiTheme.Purple) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash };
                int x = X(Samples[Selected].Time); g.DrawLine(cursor, x, area.Top, x, area.Bottom);
                if (Value(Samples[Selected],Metric) is float v) {
                    float y = area.Bottom - Math.Clamp(v / peak,0,1) * area.Height;
                    using var dot = new SolidBrush(UiTheme.Purple);
                    g.FillEllipse(dot,x-Px(3),y-Px(3),Px(6),Px(6));
                }
            }
        }
    }
}
