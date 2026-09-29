using CitizenDevMgmt.Core.Models;
using CitizenDevMgmt.Core.Services;

namespace CitizenDevMgmt.Tests;

public class GanttLayoutTests
{
    private static List<TaskItem> SampleTasks() => new()
    {
        TestData.Task(1, code: "APP-001-P", title: "親", plannedStart: new DateTime(2026, 9, 1), plannedEnd: new DateTime(2026, 9, 30)),
        TestData.Task(2, code: "APP-001-01", title: "子1", parentTaskId: 1,
            plannedStart: new DateTime(2026, 9, 1), plannedEnd: new DateTime(2026, 9, 10)),
        TestData.Task(3, code: "APP-001-02", title: "子2", parentTaskId: 1,
            plannedStart: new DateTime(2026, 9, 11), plannedEnd: new DateTime(2026, 9, 30)),
    };

    [Fact]
    public void 親タスクの直後に子タスクが並ぶ()
    {
        var layout = GanttLayout.Create(SampleTasks(), GanttScale.Week, TestData.Today);

        Assert.Equal(3, layout.Rows.Count);
        Assert.Equal(1, layout.Rows[0].Task.TaskId);
        Assert.Equal(0, layout.Rows[0].IndentLevel);
        Assert.Equal(2, layout.Rows[1].Task.TaskId);
        Assert.Equal(1, layout.Rows[1].IndentLevel);
        Assert.Equal(3, layout.Rows[2].Task.TaskId);
    }

    [Fact]
    public void 親が表示対象外でも子タスクは行として残る()
    {
        var tasks = SampleTasks().Where(t => t.TaskId != 1).ToList();

        var layout = GanttLayout.Create(tasks, GanttScale.Week, TestData.Today);

        Assert.Equal(2, layout.Rows.Count);
    }

    [Fact]
    public void 表示範囲は月初と月末に丸められる()
    {
        var layout = GanttLayout.Create(SampleTasks(), GanttScale.Day, TestData.Today);

        Assert.Equal(1, layout.RangeStart.Day);
        Assert.Equal(DateTime.DaysInMonth(layout.RangeEnd.Year, layout.RangeEnd.Month), layout.RangeEnd.Day);
        Assert.True(layout.RangeStart <= new DateTime(2026, 9, 1));
        Assert.True(layout.RangeEnd >= new DateTime(2026, 9, 30));
    }

    [Fact]
    public void 日付が無いタスクだけでも今日を含む範囲になる()
    {
        var tasks = new List<TaskItem> { TestData.Task(1, plannedStart: null, plannedEnd: null) };

        var layout = GanttLayout.Create(tasks, GanttScale.Week, TestData.Today);

        Assert.True(layout.RangeStart <= TestData.Today);
        Assert.True(layout.RangeEnd >= TestData.Today);
    }

    [Theory]
    [InlineData(GanttScale.Day, 26.0)]
    [InlineData(GanttScale.Week, 8.0)]
    [InlineData(GanttScale.Month, 3.0)]
    public void 表示単位ごとに1日あたりの幅が変わる(GanttScale scale, double expected)
    {
        var layout = GanttLayout.Create(SampleTasks(), scale, TestData.Today);

        Assert.Equal(expected, layout.PixelsPerDay);
    }

    [Fact]
    public void X座標と日付が相互に変換できる()
    {
        var layout = GanttLayout.Create(SampleTasks(), GanttScale.Day, TestData.Today);
        var date = new DateTime(2026, 9, 15);

        var x = layout.XOf(date);

        Assert.Equal(date, layout.DateOf(x));
    }

    [Fact]
    public void 範囲開始日のX座標は0()
    {
        var layout = GanttLayout.Create(SampleTasks(), GanttScale.Day, TestData.Today);

        Assert.Equal(0, layout.XOf(layout.RangeStart));
    }

    [Fact]
    public void 予定バーの幅は日数分になる()
    {
        var layout = GanttLayout.Create(SampleTasks(), GanttScale.Day, TestData.Today);
        var task = SampleTasks()[1]; // 9/1～9/10 の10日間

        var bar = layout.PlannedBar(task);

        Assert.NotNull(bar);
        Assert.Equal(10 * layout.PixelsPerDay, bar!.Value.Width);
    }

    [Fact]
    public void 予定日が無いタスクにはバーが出ない()
    {
        var layout = GanttLayout.Create(SampleTasks(), GanttScale.Day, TestData.Today);

        Assert.Null(layout.PlannedBar(TestData.Task(9, plannedStart: null, plannedEnd: null)));
    }

    [Fact]
    public void マイルストーンのバー幅は日数に依存しない()
    {
        var milestone = TestData.Task(4, milestone: true,
            plannedStart: new DateTime(2026, 9, 15), plannedEnd: new DateTime(2026, 9, 15));
        var layout = GanttLayout.Create(new List<TaskItem> { milestone }, GanttScale.Month, TestData.Today);

        var bar = layout.PlannedBar(milestone);

        Assert.NotNull(bar);
        Assert.True(bar!.Value.IsMilestone);
        Assert.True(bar.Value.Width >= layout.PixelsPerDay);
    }

    [Fact]
    public void 未完了タスクの実績バーは本日までになる()
    {
        var task = TestData.Task(5,
            plannedStart: new DateTime(2026, 9, 1), plannedEnd: new DateTime(2026, 9, 30),
            actualStart: new DateTime(2026, 9, 5));
        var layout = GanttLayout.Create(new List<TaskItem> { task }, GanttScale.Day, TestData.Today);

        var bar = layout.ActualBar(task, TestData.Today);

        Assert.NotNull(bar);
        var expectedDays = (TestData.Today - new DateTime(2026, 9, 5)).Days + 1;
        Assert.Equal(expectedDays * layout.PixelsPerDay, bar!.Value.Width);
    }

    [Fact]
    public void 未着手タスクには実績バーが出ない()
    {
        var task = TestData.Task(6, plannedStart: new DateTime(2026, 9, 1), plannedEnd: new DateTime(2026, 9, 30));

        var layout = GanttLayout.Create(new List<TaskItem> { task }, GanttScale.Day, TestData.Today);

        Assert.Null(layout.ActualBar(task, TestData.Today));
    }

    [Fact]
    public void Y座標から行を特定できる()
    {
        var layout = GanttLayout.Create(SampleTasks(), GanttScale.Week, TestData.Today);

        var row = layout.RowAt(layout.RowHeight + 3);

        Assert.NotNull(row);
        Assert.Equal(1, row!.RowIndex);
        Assert.Null(layout.RowAt(layout.TotalHeight + 50));
        Assert.Null(layout.RowAt(-5));
    }

    [Fact]
    public void 月の目盛りが範囲分だけ生成される()
    {
        var layout = GanttLayout.Create(SampleTasks(), GanttScale.Month, TestData.Today);

        var ticks = layout.EnumerateMajorTicks().ToList();

        Assert.NotEmpty(ticks);
        Assert.All(ticks, t => Assert.Contains("年", t.Label));
        Assert.Equal(layout.RangeStart.Month, ticks[0].Date.Month);
    }

    [Fact]
    public void 日単位では日付ごとの目盛りが出る()
    {
        var layout = GanttLayout.Create(SampleTasks(), GanttScale.Day, TestData.Today);

        var ticks = layout.EnumerateMinorTicks().ToList();

        Assert.Equal((layout.RangeEnd - layout.RangeStart).Days + 1, ticks.Count);
    }

    [Fact]
    public void 全体の幅と高さが行数と範囲から求まる()
    {
        var layout = GanttLayout.Create(SampleTasks(), GanttScale.Week, TestData.Today);

        Assert.Equal(layout.Rows.Count * layout.RowHeight, layout.TotalHeight);
        Assert.Equal(((layout.RangeEnd - layout.RangeStart).Days + 1) * layout.PixelsPerDay, layout.TotalWidth);
    }
}
