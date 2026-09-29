using CitizenDevMgmt.Core.Models;

namespace CitizenDevMgmt.Core.Services;

/// <summary>ガントチャートの時間軸の粒度。</summary>
public enum GanttScale
{
    /// <summary>日単位（1日 ≒ 26px）</summary>
    Day,

    /// <summary>週単位（1日 ≒ 8px）</summary>
    Week,

    /// <summary>月単位（1日 ≒ 3px）</summary>
    Month,
}

/// <summary>ガント1行分の情報。</summary>
public sealed class GanttRow
{
    public required TaskItem Task { get; init; }

    /// <summary>0始まりの行番号。</summary>
    public int RowIndex { get; init; }

    /// <summary>子タスクなら1、親タスク・独立タスクなら0。</summary>
    public int IndentLevel { get; init; }
}

/// <summary>バーの描画位置（px）。</summary>
public readonly record struct GanttBar(double X, double Width, bool IsMilestone)
{
    public double Right => X + Width;
}

/// <summary>
/// ガントチャートの座標計算（描画ライブラリに依存しないため単体テスト可能）。
/// </summary>
public sealed class GanttLayout
{
    public const int DefaultRowHeight = 26;

    private GanttLayout(DateTime rangeStart, DateTime rangeEnd, GanttScale scale, IReadOnlyList<GanttRow> rows, int rowHeight)
    {
        RangeStart = rangeStart;
        RangeEnd = rangeEnd;
        Scale = scale;
        Rows = rows;
        RowHeight = rowHeight;
    }

    public DateTime RangeStart { get; }
    public DateTime RangeEnd { get; }
    public GanttScale Scale { get; }
    public IReadOnlyList<GanttRow> Rows { get; }
    public int RowHeight { get; }

    public double PixelsPerDay => Scale switch
    {
        GanttScale.Day => 26.0,
        GanttScale.Week => 8.0,
        _ => 3.0,
    };

    /// <summary>時間軸全体の幅（px）。</summary>
    public double TotalWidth => Math.Max(1, (RangeEnd - RangeStart).Days + 1) * PixelsPerDay;

    /// <summary>行領域全体の高さ（px）。</summary>
    public int TotalHeight => Rows.Count * RowHeight;

    /// <summary>
    /// 表示対象のタスクから配置を計算する。
    /// 親タスク → その子タスク の順に並べ、日付が未設定のタスクは行だけ確保する。
    /// </summary>
    public static GanttLayout Create(IEnumerable<TaskItem> tasks, GanttScale scale, DateTime today,
        int rowHeight = DefaultRowHeight)
    {
        var all = tasks.ToList();
        var rows = new List<GanttRow>();
        var index = 0;

        var parents = all.Where(t => !t.ParentTaskId.HasValue)
                         .OrderBy(t => string.IsNullOrEmpty(t.AppCode) ? "ZZZ" : t.AppCode)
                         .ThenBy(t => t.SortOrder)
                         .ThenBy(t => t.TaskId)
                         .ToList();
        var childLookup = all.Where(t => t.ParentTaskId.HasValue)
                             .GroupBy(t => t.ParentTaskId!.Value)
                             .ToDictionary(g => g.Key, g => g.OrderBy(t => t.SortOrder).ThenBy(t => t.TaskId).ToList());

        foreach (var parent in parents)
        {
            rows.Add(new GanttRow { Task = parent, RowIndex = index++, IndentLevel = 0 });
            if (!childLookup.TryGetValue(parent.TaskId, out var children))
            {
                continue;
            }

            foreach (var child in children)
            {
                rows.Add(new GanttRow { Task = child, RowIndex = index++, IndentLevel = 1 });
            }

            childLookup.Remove(parent.TaskId);
        }

        // 親が表示対象外の子タスクも取りこぼさない
        foreach (var orphan in childLookup.Values.SelectMany(x => x).OrderBy(t => t.TaskId))
        {
            rows.Add(new GanttRow { Task = orphan, RowIndex = index++, IndentLevel = 1 });
        }

        var (start, end) = CalculateRange(all, today, scale);
        return new GanttLayout(start, end, scale, rows, rowHeight);
    }

    /// <summary>表示範囲（月初～月末に丸める）。</summary>
    internal static (DateTime Start, DateTime End) CalculateRange(IReadOnlyCollection<TaskItem> tasks, DateTime today, GanttScale scale)
    {
        var dates = new List<DateTime>();
        foreach (var task in tasks)
        {
            if (task.PlannedStartDate.HasValue) dates.Add(task.PlannedStartDate.Value);
            if (task.PlannedEndDate.HasValue) dates.Add(task.PlannedEndDate.Value);
            if (task.ActualStartDate.HasValue) dates.Add(task.ActualStartDate.Value);
            if (task.ActualEndDate.HasValue) dates.Add(task.ActualEndDate.Value);
        }

        if (dates.Count == 0)
        {
            dates.Add(today);
        }

        var min = dates.Min().Date;
        var max = dates.Max().Date;

        // 今日が範囲外でも今日線を描けるようにする
        min = min < today.Date ? min : today.Date;
        max = max > today.Date ? max : today.Date;

        var padding = scale switch
        {
            GanttScale.Day => 3,
            GanttScale.Week => 7,
            _ => 15,
        };

        min = min.AddDays(-padding);
        max = max.AddDays(padding);

        var start = new DateTime(min.Year, min.Month, 1);
        var end = new DateTime(max.Year, max.Month, DateTime.DaysInMonth(max.Year, max.Month));
        return (start, end);
    }

    /// <summary>日付に対応するX座標（px）。範囲開始日が0。</summary>
    public double XOf(DateTime date) => (date.Date - RangeStart).Days * PixelsPerDay;

    /// <summary>X座標に対応する日付。</summary>
    public DateTime DateOf(double x) => RangeStart.AddDays(Math.Floor(x / PixelsPerDay));

    /// <summary>行番号に対応するY座標（px）。</summary>
    public int YOf(int rowIndex) => rowIndex * RowHeight;

    /// <summary>Y座標に対応する行（範囲外は null）。</summary>
    public GanttRow? RowAt(double y)
    {
        if (y < 0)
        {
            return null;
        }

        var index = (int)(y / RowHeight);
        return index >= 0 && index < Rows.Count ? Rows[index] : null;
    }

    /// <summary>予定期間のバー。日付が無い場合は null。</summary>
    public GanttBar? PlannedBar(TaskItem task)
    {
        if (task.PlannedStartDate is null || task.PlannedEndDate is null)
        {
            return null;
        }

        return BuildBar(task.PlannedStartDate.Value, task.PlannedEndDate.Value, task.IsMilestone);
    }

    /// <summary>実績期間のバー。未着手なら null。未完了なら本日までを描く。</summary>
    public GanttBar? ActualBar(TaskItem task, DateTime today)
    {
        if (task.ActualStartDate is null)
        {
            return null;
        }

        var end = task.ActualEndDate ?? today.Date;
        if (end < task.ActualStartDate.Value)
        {
            end = task.ActualStartDate.Value;
        }

        return BuildBar(task.ActualStartDate.Value, end, false);
    }

    private GanttBar BuildBar(DateTime start, DateTime end, bool isMilestone)
    {
        var x = XOf(start);
        var width = ((end.Date - start.Date).Days + 1) * PixelsPerDay;
        if (isMilestone)
        {
            width = Math.Max(PixelsPerDay, RowHeight * 0.6);
        }

        return new GanttBar(x, Math.Max(width, 3), isMilestone);
    }

    /// <summary>時間軸の目盛り（上段＝年月、下段＝日/週/月）。</summary>
    public IEnumerable<(DateTime Date, double X, double Width, string Label)> EnumerateMajorTicks()
    {
        var cursor = new DateTime(RangeStart.Year, RangeStart.Month, 1);
        while (cursor <= RangeEnd)
        {
            var next = cursor.AddMonths(1);
            var from = cursor < RangeStart ? RangeStart : cursor;
            var to = next > RangeEnd ? RangeEnd.AddDays(1) : next;
            var x = XOf(from);
            var width = (to.Date - from.Date).Days * PixelsPerDay;
            yield return (cursor, x, width, $"{cursor.Year}年{cursor.Month}月");
            cursor = next;
        }
    }

    /// <summary>下段の目盛り。</summary>
    public IEnumerable<(DateTime Date, double X, double Width, string Label)> EnumerateMinorTicks()
    {
        switch (Scale)
        {
            case GanttScale.Day:
                for (var d = RangeStart; d <= RangeEnd; d = d.AddDays(1))
                {
                    yield return (d, XOf(d), PixelsPerDay, d.Day.ToString());
                }

                break;

            case GanttScale.Week:
                var weekStart = RangeStart.AddDays(-(int)RangeStart.DayOfWeek);
                for (var d = weekStart; d <= RangeEnd; d = d.AddDays(7))
                {
                    var from = d < RangeStart ? RangeStart : d;
                    var to = d.AddDays(7) > RangeEnd ? RangeEnd.AddDays(1) : d.AddDays(7);
                    yield return (from, XOf(from), (to - from).Days * PixelsPerDay, $"{from.Month}/{from.Day}");
                }

                break;

            default:
                foreach (var tick in EnumerateMajorTicks())
                {
                    yield return (tick.Date, tick.X, tick.Width, $"{tick.Date.Month}月");
                }

                break;
        }
    }
}
