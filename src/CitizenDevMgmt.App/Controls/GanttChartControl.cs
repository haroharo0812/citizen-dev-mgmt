using System.Drawing.Drawing2D;
using CitizenDevMgmt.Core.Models;
using CitizenDevMgmt.Core.Services;

namespace CitizenDevMgmt.App.Controls;

/// <summary>
/// ガントチャート（要件②）。左側にタスク情報、右側に時間軸のバーを自前描画する。
/// 座標計算は Core の GanttLayout に委譲しているため、描画だけを担当する。
/// </summary>
public sealed class GanttChartControl : UserControl
{
    private const int HeaderHeight = 44;
    private const int ColumnTitleWidth = 226;
    private const int ColumnAssigneeWidth = 74;
    private const int ColumnPeriodWidth = 116;
    private const int ColumnProgressWidth = 44;
    private const int LeftWidth = ColumnTitleWidth + ColumnAssigneeWidth + ColumnPeriodWidth + ColumnProgressWidth;

    private readonly VScrollBar _vScroll = new();
    private readonly HScrollBar _hScroll = new();
    private readonly ToolTip _toolTip = new();

    private GanttLayout? _layout;
    private List<TaskDependency> _dependencies = new();
    private DateTime _today = DateTime.Today;
    private int _selectedTaskId;
    private int _hoverTaskId;
    private string _lastTooltipKey = string.Empty;

    public GanttChartControl()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
                 | ControlStyles.ResizeRedraw, true);
        BackColor = Color.White;
        DoubleBuffered = true;

        _vScroll.Dock = DockStyle.Right;
        _vScroll.Scroll += (_, _) => Invalidate();
        _hScroll.Dock = DockStyle.Bottom;
        _hScroll.Scroll += (_, _) => Invalidate();
        Controls.Add(_vScroll);
        Controls.Add(_hScroll);

        _toolTip.AutoPopDelay = 20000;
        _toolTip.InitialDelay = 350;
        _toolTip.ReshowDelay = 100;
    }

    /// <summary>行（タスク）を選択したとき。</summary>
    public event EventHandler<TaskItem>? TaskSelected;

    /// <summary>行をダブルクリックしたとき。</summary>
    public event EventHandler<TaskItem>? TaskActivated;

    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public GanttScale TimeScale { get; private set; } = GanttScale.Week;

    public int SelectedTaskId => _selectedTaskId;

    public TaskItem? SelectedTask => _layout?.Rows.FirstOrDefault(r => r.Task.TaskId == _selectedTaskId)?.Task;

    public int RowCount => _layout?.Rows.Count ?? 0;

    public void SetData(IEnumerable<TaskItem> tasks, IEnumerable<TaskDependency> dependencies, GanttScale scale, DateTime today)
    {
        TimeScale = scale;
        _today = today.Date;
        _dependencies = dependencies.ToList();
        _layout = GanttLayout.Create(tasks, scale, _today);
        UpdateScrollBars();
        Invalidate();
    }

    /// <summary>今日の位置までスクロールする。</summary>
    public void ScrollToToday()
    {
        if (_layout is null)
        {
            return;
        }

        var x = _layout.XOf(_today) - TimelineWidth / 2.0;
        _hScroll.Value = (int)Math.Clamp(x, _hScroll.Minimum, Math.Max(_hScroll.Minimum, _hScroll.Maximum - _hScroll.LargeChange + 1));
        Invalidate();
    }

    public void SelectTask(int taskId)
    {
        _selectedTaskId = taskId;
        EnsureVisible(taskId);
        Invalidate();
    }

    private int TimelineWidth => Math.Max(0, ClientSize.Width - LeftWidth - _vScroll.Width);

    private int RowsAreaHeight => Math.Max(0, ClientSize.Height - HeaderHeight - _hScroll.Height);

    private void UpdateScrollBars()
    {
        if (_layout is null)
        {
            return;
        }

        var contentHeight = _layout.TotalHeight;
        _vScroll.Minimum = 0;
        _vScroll.LargeChange = Math.Max(1, RowsAreaHeight);
        _vScroll.SmallChange = _layout.RowHeight;
        _vScroll.Maximum = Math.Max(0, contentHeight);
        _vScroll.Value = Math.Clamp(_vScroll.Value, 0, Math.Max(0, _vScroll.Maximum - _vScroll.LargeChange + 1));

        var contentWidth = (int)_layout.TotalWidth;
        _hScroll.Minimum = 0;
        _hScroll.LargeChange = Math.Max(1, TimelineWidth);
        _hScroll.SmallChange = (int)Math.Max(1, _layout.PixelsPerDay);
        _hScroll.Maximum = Math.Max(0, contentWidth);
        _hScroll.Value = Math.Clamp(_hScroll.Value, 0, Math.Max(0, _hScroll.Maximum - _hScroll.LargeChange + 1));
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        UpdateScrollBars();
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (_layout is null)
        {
            return;
        }

        if (ModifierKeys.HasFlag(Keys.Shift))
        {
            var step = e.Delta > 0 ? -60 : 60;
            _hScroll.Value = Math.Clamp(_hScroll.Value + step, _hScroll.Minimum,
                Math.Max(_hScroll.Minimum, _hScroll.Maximum - _hScroll.LargeChange + 1));
        }
        else
        {
            var step = e.Delta > 0 ? -_layout.RowHeight * 3 : _layout.RowHeight * 3;
            _vScroll.Value = Math.Clamp(_vScroll.Value + step, _vScroll.Minimum,
                Math.Max(_vScroll.Minimum, _vScroll.Maximum - _vScroll.LargeChange + 1));
        }

        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        var row = RowAtPoint(e.Location);
        if (row is null)
        {
            return;
        }

        _selectedTaskId = row.Task.TaskId;
        Invalidate();
        TaskSelected?.Invoke(this, row.Task);
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        var row = RowAtPoint(e.Location);
        if (row is not null)
        {
            TaskActivated?.Invoke(this, row.Task);
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var row = RowAtPoint(e.Location);
        var taskId = row?.Task.TaskId ?? 0;
        if (taskId != _hoverTaskId)
        {
            _hoverTaskId = taskId;
            Invalidate();
        }

        if (row is null)
        {
            _toolTip.Hide(this);
            _lastTooltipKey = string.Empty;
            return;
        }

        var key = row.Task.TaskId.ToString();
        if (key != _lastTooltipKey)
        {
            _lastTooltipKey = key;
            _toolTip.SetToolTip(this, BuildTooltip(row.Task));
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hoverTaskId = 0;
        Invalidate();
    }

    private static string BuildTooltip(TaskItem task)
    {
        var lines = new List<string>
        {
            $"{task.TaskCode}  {task.Title}",
            $"状態: {task.StatusName}（進捗 {task.ProgressRate}%）",
            $"カテゴリ: {task.CategoryName}",
            $"担当: {(string.IsNullOrEmpty(task.AssigneeName) ? "未割当" : task.AssigneeName)}",
            $"予定: {Format(task.PlannedStartDate)} ～ {Format(task.PlannedEndDate)}",
            $"実績: {Format(task.ActualStartDate)} ～ {Format(task.ActualEndDate)}",
            $"工数: 予定 {task.EstimateHours:0.#}h / 実績 {task.ActualHours:0.#}h",
        };

        if (task.DelayDays > 0)
        {
            lines.Add($"遅延: {task.DelayDays}日");
        }

        if (task.CommentCount > 0)
        {
            lines.Add($"チャット: {task.CommentCount}件" + (task.UnreadCommentCount > 0 ? $"（未読 {task.UnreadCommentCount}）" : string.Empty));
        }

        return string.Join(Environment.NewLine, lines);

        static string Format(DateTime? value) => value?.ToString("yyyy/MM/dd") ?? "－";
    }

    private GanttRow? RowAtPoint(Point point)
    {
        if (_layout is null || point.Y < HeaderHeight || point.Y > HeaderHeight + RowsAreaHeight)
        {
            return null;
        }

        var y = point.Y - HeaderHeight + _vScroll.Value;
        return _layout.RowAt(y);
    }

    private void EnsureVisible(int taskId)
    {
        if (_layout is null)
        {
            return;
        }

        var row = _layout.Rows.FirstOrDefault(r => r.Task.TaskId == taskId);
        if (row is null)
        {
            return;
        }

        var top = _layout.YOf(row.RowIndex);
        if (top < _vScroll.Value)
        {
            _vScroll.Value = Math.Max(0, top);
        }
        else if (top + _layout.RowHeight > _vScroll.Value + RowsAreaHeight)
        {
            var target = top + _layout.RowHeight - RowsAreaHeight;
            _vScroll.Value = Math.Clamp(target, 0, Math.Max(0, _vScroll.Maximum - _vScroll.LargeChange + 1));
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Color.White);

        if (_layout is null || _layout.Rows.Count == 0)
        {
            TextRenderer.DrawText(g, "表示対象のタスクがありません。条件を変更してください。", UiTheme.FontNormal,
                new Rectangle(0, 0, ClientSize.Width - _vScroll.Width, ClientSize.Height - _hScroll.Height),
                UiTheme.SubText, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }

        var timelineWidth = TimelineWidth;
        var rowsHeight = RowsAreaHeight;

        DrawTimelineHeader(g, timelineWidth);
        DrawLeftHeader(g);

        var clip = g.Clip;
        g.SetClip(new Rectangle(0, HeaderHeight, LeftWidth + timelineWidth, rowsHeight));

        DrawRowBackgrounds(g, timelineWidth, rowsHeight);
        DrawTimelineGrid(g, timelineWidth, rowsHeight);
        DrawDependencies(g, timelineWidth);
        DrawBars(g, timelineWidth);
        DrawLeftColumns(g);

        g.Clip = clip;

        DrawTodayLine(g, timelineWidth, rowsHeight);

        using var borderPen = new Pen(Color.FromArgb(198, 206, 218));
        g.DrawLine(borderPen, LeftWidth, 0, LeftWidth, HeaderHeight + rowsHeight);
        g.DrawLine(borderPen, 0, HeaderHeight, LeftWidth + timelineWidth, HeaderHeight);
    }

    private void DrawLeftHeader(Graphics g)
    {
        var rect = new Rectangle(0, 0, LeftWidth, HeaderHeight);
        using (var brush = new SolidBrush(Color.FromArgb(236, 240, 246)))
        {
            g.FillRectangle(brush, rect);
        }

        var x = 0;
        DrawHeaderCell("タスク", ColumnTitleWidth);
        DrawHeaderCell("担当", ColumnAssigneeWidth);
        DrawHeaderCell("予定期間", ColumnPeriodWidth);
        DrawHeaderCell("進捗", ColumnProgressWidth);

        void DrawHeaderCell(string text, int width)
        {
            TextRenderer.DrawText(g, text, UiTheme.FontBold, new Rectangle(x + 6, 0, width - 8, HeaderHeight),
                Color.FromArgb(40, 52, 70), TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
            x += width;
            using var pen = new Pen(Color.FromArgb(214, 220, 230));
            g.DrawLine(pen, x, 6, x, HeaderHeight - 6);
        }
    }

    private void DrawTimelineHeader(Graphics g, int timelineWidth)
    {
        if (_layout is null)
        {
            return;
        }

        var rect = new Rectangle(LeftWidth, 0, timelineWidth, HeaderHeight);
        using (var brush = new SolidBrush(Color.FromArgb(236, 240, 246)))
        {
            g.FillRectangle(brush, rect);
        }

        var clip = g.Clip;
        g.SetClip(rect);
        var offset = LeftWidth - _hScroll.Value;

        using (var pen = new Pen(Color.FromArgb(206, 214, 226)))
        {
            foreach (var (_, x, width, label) in _layout.EnumerateMajorTicks())
            {
                var left = (float)(offset + x);
                if (left + width < LeftWidth || left > LeftWidth + timelineWidth)
                {
                    continue;
                }

                g.DrawLine(pen, left, 0, left, HeaderHeight);
                TextRenderer.DrawText(g, label, UiTheme.FontBold,
                    new Rectangle((int)left + 4, 2, (int)Math.Max(10, width) - 6, 20),
                    Color.FromArgb(40, 52, 70), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }

            foreach (var (date, x, width, label) in _layout.EnumerateMinorTicks())
            {
                var left = (float)(offset + x);
                if (left + width < LeftWidth || left > LeftWidth + timelineWidth)
                {
                    continue;
                }

                var isHoliday = date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
                if (TimeScale == GanttScale.Day && isHoliday)
                {
                    using var weekendBrush = new SolidBrush(UiTheme.WeekendBack);
                    g.FillRectangle(weekendBrush, left, 22, (float)width, HeaderHeight - 22);
                }

                g.DrawLine(pen, left, 22, left, HeaderHeight);
                if (width >= 14)
                {
                    var color = date.DayOfWeek switch
                    {
                        DayOfWeek.Sunday => Color.FromArgb(190, 60, 60),
                        DayOfWeek.Saturday => Color.FromArgb(50, 90, 175),
                        _ => Color.FromArgb(70, 80, 96),
                    };
                    TextRenderer.DrawText(g, label, UiTheme.FontSmall,
                        new Rectangle((int)left, 22, (int)width, HeaderHeight - 22), color,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
            }
        }

        g.Clip = clip;
    }

    private void DrawRowBackgrounds(Graphics g, int timelineWidth, int rowsHeight)
    {
        if (_layout is null)
        {
            return;
        }

        var firstRow = Math.Max(0, _vScroll.Value / _layout.RowHeight);
        var lastRow = Math.Min(_layout.Rows.Count - 1, (_vScroll.Value + rowsHeight) / _layout.RowHeight);

        for (var i = firstRow; i <= lastRow; i++)
        {
            var row = _layout.Rows[i];
            var y = HeaderHeight + _layout.YOf(i) - _vScroll.Value;
            var rect = new Rectangle(0, y, LeftWidth + timelineWidth, _layout.RowHeight);

            Color back;
            if (row.Task.TaskId == _selectedTaskId)
            {
                back = UiTheme.AccentLight;
            }
            else if (row.Task.TaskId == _hoverTaskId)
            {
                back = Color.FromArgb(243, 247, 252);
            }
            else if (row.IndentLevel == 0)
            {
                back = Color.FromArgb(246, 248, 251);
            }
            else
            {
                back = i % 2 == 0 ? Color.White : UiTheme.GridAlternate;
            }

            using var brush = new SolidBrush(back);
            g.FillRectangle(brush, rect);

            using var linePen = new Pen(UiTheme.GridLine);
            g.DrawLine(linePen, 0, rect.Bottom - 1, rect.Right, rect.Bottom - 1);
        }
    }

    private void DrawTimelineGrid(Graphics g, int timelineWidth, int rowsHeight)
    {
        if (_layout is null)
        {
            return;
        }

        var offset = LeftWidth - _hScroll.Value;
        using var pen = new Pen(Color.FromArgb(235, 239, 245));

        foreach (var (date, x, width, _) in _layout.EnumerateMinorTicks())
        {
            var left = (float)(offset + x);
            if (left + width < LeftWidth || left > LeftWidth + timelineWidth)
            {
                continue;
            }

            if (TimeScale == GanttScale.Day && date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            {
                using var weekendBrush = new SolidBrush(date.DayOfWeek == DayOfWeek.Sunday ? UiTheme.HolidayBack : UiTheme.WeekendBack);
                g.FillRectangle(weekendBrush, left, HeaderHeight, (float)width, rowsHeight);
            }

            g.DrawLine(pen, left, HeaderHeight, left, HeaderHeight + rowsHeight);
        }

        using var monthPen = new Pen(Color.FromArgb(220, 226, 236));
        foreach (var (_, x, _, _) in _layout.EnumerateMajorTicks())
        {
            var left = (float)(offset + x);
            if (left < LeftWidth || left > LeftWidth + timelineWidth)
            {
                continue;
            }

            g.DrawLine(monthPen, left, HeaderHeight, left, HeaderHeight + rowsHeight);
        }
    }

    private void DrawBars(Graphics g, int timelineWidth)
    {
        if (_layout is null)
        {
            return;
        }

        var offset = LeftWidth - _hScroll.Value;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var firstRow = Math.Max(0, _vScroll.Value / _layout.RowHeight);
        var lastRow = Math.Min(_layout.Rows.Count - 1, (_vScroll.Value + RowsAreaHeight) / _layout.RowHeight);

        for (var i = firstRow; i <= lastRow; i++)
        {
            var row = _layout.Rows[i];
            var task = row.Task;
            var y = HeaderHeight + _layout.YOf(i) - _vScroll.Value;
            var planned = _layout.PlannedBar(task);
            if (planned is null)
            {
                continue;
            }

            var categoryColor = UiTheme.ParseColor(task.CategoryColor);
            var barHeight = row.IndentLevel == 0 ? 10 : 14;
            var barTop = y + (_layout.RowHeight - barHeight) / 2f;
            var x = (float)(offset + planned.Value.X);
            var width = (float)planned.Value.Width;

            if (x + width < LeftWidth || x > LeftWidth + timelineWidth)
            {
                continue;
            }

            if (task.IsMilestone)
            {
                DrawMilestone(g, x, y + _layout.RowHeight / 2f, categoryColor, task.Kind == StatusKind.Done);
                continue;
            }

            if (row.IndentLevel == 0)
            {
                // 親タスク（サマリ行）は細い帯で表現する
                var summaryRect = new RectangleF(x, barTop, width, barHeight);
                UiTheme.FillRounded(g, summaryRect, 2, Color.FromArgb(120, 132, 150));
                var doneWidth = width * task.ProgressRate / 100f;
                if (doneWidth > 0)
                {
                    UiTheme.FillRounded(g, new RectangleF(x, barTop, doneWidth, barHeight), 2, Color.FromArgb(60, 74, 96));
                }

                using var capPen = new Pen(Color.FromArgb(90, 102, 120), 1.5f);
                g.DrawLine(capPen, x, barTop, x, barTop + barHeight + 3);
                g.DrawLine(capPen, x + width, barTop, x + width, barTop + barHeight + 3);
            }
            else
            {
                var barRect = new RectangleF(x, barTop, width, barHeight);
                var baseColor = task.Kind switch
                {
                    StatusKind.Canceled => Color.FromArgb(190, 194, 200),
                    StatusKind.Suspended => Color.FromArgb(198, 190, 140),
                    _ => UiTheme.Lighten(categoryColor, 0.62),
                };

                UiTheme.FillRounded(g, barRect, 3, baseColor);

                var progressWidth = width * task.ProgressRate / 100f;
                if (progressWidth > 1)
                {
                    using var progressBrush = new LinearGradientBrush(
                        new RectangleF(barRect.X, barRect.Y, Math.Max(progressWidth, 2), barRect.Height + 1),
                        UiTheme.Lighten(categoryColor, 0.15), categoryColor, LinearGradientMode.Vertical);
                    using var path = UiTheme.RoundedRect(new RectangleF(x, barTop, progressWidth, barHeight), 3);
                    g.FillPath(progressBrush, path);
                }

                var borderColor = task.DelayDays > 0 ? UiTheme.TodayLine : UiTheme.Darken(categoryColor, 0.15);
                UiTheme.DrawRounded(g, barRect, 3, borderColor, task.DelayDays > 0 ? 1.6f : 1f);

                // 実績バー（未完了は本日まで）
                var actual = _layout.ActualBar(task, _today);
                if (actual is not null && task.Kind != StatusKind.NotStarted)
                {
                    var ax = (float)(offset + actual.Value.X);
                    var aw = (float)actual.Value.Width;
                    using var actualBrush = new SolidBrush(Color.FromArgb(150, 90, 100, 116));
                    g.FillRectangle(actualBrush, ax, barTop + barHeight + 1, aw, 3);
                }
            }

            // 遅延日数・進捗をバー右に表示
            if (TimeScale != GanttScale.Month)
            {
                var label = task.DelayDays > 0 ? $"{task.ProgressRate}%（{task.DelayDays}日遅延）" : $"{task.ProgressRate}%";
                TextRenderer.DrawText(g, label, UiTheme.FontSmall,
                    new Rectangle((int)(x + width) + 4, y, 120, _layout.RowHeight),
                    task.DelayDays > 0 ? UiTheme.DangerText : UiTheme.SubText,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
            }
        }

        g.SmoothingMode = SmoothingMode.Default;
    }

    private static void DrawMilestone(Graphics g, float x, float centerY, Color color, bool isDone)
    {
        const float size = 7f;
        var points = new[]
        {
            new PointF(x, centerY - size),
            new PointF(x + size, centerY),
            new PointF(x, centerY + size),
            new PointF(x - size, centerY),
        };

        using var brush = new SolidBrush(isDone ? color : Color.White);
        using var pen = new Pen(UiTheme.Darken(color, 0.2), 1.6f);
        g.FillPolygon(brush, points);
        g.DrawPolygon(pen, points);
    }

    private void DrawDependencies(Graphics g, int timelineWidth)
    {
        if (_layout is null || _dependencies.Count == 0 || TimeScale == GanttScale.Month)
        {
            return;
        }

        var rowIndex = _layout.Rows.ToDictionary(r => r.Task.TaskId, r => r);
        var offset = LeftWidth - _hScroll.Value;

        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var pen = new Pen(Color.FromArgb(225, 110, 124, 148), 1.4f)
        {
            EndCap = LineCap.ArrowAnchor,
        };

        foreach (var dependency in _dependencies)
        {
            if (!rowIndex.TryGetValue(dependency.PredecessorTaskId, out var preRow)
                || !rowIndex.TryGetValue(dependency.SuccessorTaskId, out var sucRow))
            {
                continue;
            }

            var preBar = _layout.PlannedBar(preRow.Task);
            var sucBar = _layout.PlannedBar(sucRow.Task);
            if (preBar is null || sucBar is null)
            {
                continue;
            }

            var x1 = (float)(offset + preBar.Value.Right);
            var y1 = HeaderHeight + _layout.YOf(preRow.RowIndex) - _vScroll.Value + _layout.RowHeight / 2f;
            var x2 = (float)(offset + sucBar.Value.X);
            var y2 = HeaderHeight + _layout.YOf(sucRow.RowIndex) - _vScroll.Value + _layout.RowHeight / 2f;

            if (Math.Max(x1, x2) < LeftWidth || Math.Min(x1, x2) > LeftWidth + timelineWidth)
            {
                continue;
            }

            var midX = x2 >= x1 + 12 ? x1 + (x2 - x1) / 2 : x1 + 10;
            var points = new[]
            {
                new PointF(x1, y1),
                new PointF(midX, y1),
                new PointF(midX, y2),
                new PointF(x2 - 2, y2),
            };
            g.DrawLines(pen, points);
        }

        g.SmoothingMode = SmoothingMode.Default;
    }

    private void DrawLeftColumns(Graphics g)
    {
        if (_layout is null)
        {
            return;
        }

        var firstRow = Math.Max(0, _vScroll.Value / _layout.RowHeight);
        var lastRow = Math.Min(_layout.Rows.Count - 1, (_vScroll.Value + RowsAreaHeight) / _layout.RowHeight);

        // 左側はタイムラインの上に描くため、いったん背景で塗りつぶす
        using (var brush = new SolidBrush(Color.White))
        {
            g.FillRectangle(brush, 0, HeaderHeight, LeftWidth, RowsAreaHeight);
        }

        for (var i = firstRow; i <= lastRow; i++)
        {
            var row = _layout.Rows[i];
            var task = row.Task;
            var y = HeaderHeight + _layout.YOf(i) - _vScroll.Value;

            Color back;
            if (task.TaskId == _selectedTaskId)
            {
                back = UiTheme.AccentLight;
            }
            else if (task.TaskId == _hoverTaskId)
            {
                back = Color.FromArgb(243, 247, 252);
            }
            else if (row.IndentLevel == 0)
            {
                back = Color.FromArgb(243, 246, 250);
            }
            else
            {
                back = i % 2 == 0 ? Color.White : UiTheme.GridAlternate;
            }

            using (var brush = new SolidBrush(back))
            {
                g.FillRectangle(brush, 0, y, LeftWidth, _layout.RowHeight);
            }

            // カテゴリ色のマーカー
            using (var markerBrush = new SolidBrush(UiTheme.ParseColor(task.CategoryColor)))
            {
                g.FillRectangle(markerBrush, 2, y + 5, 3, _layout.RowHeight - 11);
            }

            var indent = row.IndentLevel * 14;
            var titleFont = row.IndentLevel == 0 ? UiTheme.FontBold : UiTheme.FontNormal;
            var titleColor = task.Kind == StatusKind.Canceled ? UiTheme.SubText : Color.FromArgb(34, 44, 60);

            var title = task.Title;
            if (task.UnreadCommentCount > 0)
            {
                title = "● " + title;
            }

            TextRenderer.DrawText(g, title, titleFont,
                new Rectangle(10 + indent, y, ColumnTitleWidth - 12 - indent, _layout.RowHeight),
                titleColor, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            TextRenderer.DrawText(g, task.AssigneeName, UiTheme.FontSmall,
                new Rectangle(ColumnTitleWidth + 4, y, ColumnAssigneeWidth - 6, _layout.RowHeight),
                Color.FromArgb(70, 80, 96), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            var period = task.PlannedStartDate.HasValue && task.PlannedEndDate.HasValue
                ? $"{task.PlannedStartDate:MM/dd} - {task.PlannedEndDate:MM/dd}"
                : "－";
            TextRenderer.DrawText(g, period, UiTheme.FontSmall,
                new Rectangle(ColumnTitleWidth + ColumnAssigneeWidth + 4, y, ColumnPeriodWidth - 6, _layout.RowHeight),
                task.DelayDays > 0 ? UiTheme.DangerText : Color.FromArgb(70, 80, 96),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter);

            TextRenderer.DrawText(g, $"{task.ProgressRate}%", UiTheme.FontSmall,
                new Rectangle(ColumnTitleWidth + ColumnAssigneeWidth + ColumnPeriodWidth, y, ColumnProgressWidth - 6, _layout.RowHeight),
                Color.FromArgb(70, 80, 96), TextFormatFlags.Right | TextFormatFlags.VerticalCenter);

            using var linePen = new Pen(UiTheme.GridLine);
            g.DrawLine(linePen, 0, y + _layout.RowHeight - 1, LeftWidth, y + _layout.RowHeight - 1);
        }
    }

    private void DrawTodayLine(Graphics g, int timelineWidth, int rowsHeight)
    {
        if (_layout is null)
        {
            return;
        }

        var x = (float)(LeftWidth - _hScroll.Value + _layout.XOf(_today));
        if (x < LeftWidth || x > LeftWidth + timelineWidth)
        {
            return;
        }

        using var pen = new Pen(UiTheme.TodayLine, 1.4f) { DashStyle = DashStyle.Dash };
        g.DrawLine(pen, x, HeaderHeight - 12, x, HeaderHeight + rowsHeight);

        var label = "本日";
        var size = TextRenderer.MeasureText(g, label, UiTheme.FontSmall);
        var rect = new RectangleF(x - size.Width / 2f - 4, HeaderHeight - 26, size.Width + 8, 15);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        UiTheme.FillRounded(g, rect, 3, UiTheme.TodayLine);
        g.SmoothingMode = SmoothingMode.Default;
        TextRenderer.DrawText(g, label, UiTheme.FontSmall, Rectangle.Round(rect), Color.White,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }
}
