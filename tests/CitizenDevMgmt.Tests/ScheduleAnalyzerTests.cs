using CitizenDevMgmt.Core.Models;
using CitizenDevMgmt.Core.Services;

namespace CitizenDevMgmt.Tests;

public class ScheduleAnalyzerTests
{
    [Fact]
    public void 自分自身への依存は循環とみなす()
    {
        Assert.True(ScheduleAnalyzer.WouldCreateCycle(Array.Empty<TaskDependency>(), 1, 1));
    }

    [Fact]
    public void 直接の逆方向依存は循環になる()
    {
        var existing = new[] { TestData.Dependency(1, 2) };

        Assert.True(ScheduleAnalyzer.WouldCreateCycle(existing, 2, 1));
    }

    [Fact]
    public void 間接的な循環も検出する()
    {
        var existing = new[]
        {
            TestData.Dependency(1, 2),
            TestData.Dependency(2, 3),
            TestData.Dependency(3, 4),
        };

        Assert.True(ScheduleAnalyzer.WouldCreateCycle(existing, 4, 1));
    }

    [Fact]
    public void 循環しない依存は追加できる()
    {
        var existing = new[]
        {
            TestData.Dependency(1, 2),
            TestData.Dependency(2, 3),
        };

        Assert.False(ScheduleAnalyzer.WouldCreateCycle(existing, 1, 3));
    }

    [Fact]
    public void FS依存で後続が先行より前に始まると矛盾として検出する()
    {
        var tasks = new[]
        {
            TestData.Task(1, plannedStart: new DateTime(2026, 9, 1), plannedEnd: new DateTime(2026, 9, 10)),
            TestData.Task(2, code: "TSK-0002", plannedStart: new DateTime(2026, 9, 5), plannedEnd: new DateTime(2026, 9, 20)),
        };
        var dependencies = new[] { TestData.Dependency(1, 2) };

        var issues = ScheduleAnalyzer.FindDependencyIssues(tasks, dependencies);

        Assert.Contains(issues, i => i.Level == ScheduleIssueLevel.Error && i.TaskId == 2);
    }

    [Fact]
    public void FS依存で日程が正しければエラーにならない()
    {
        var tasks = new[]
        {
            TestData.Task(1, statusKind: "DONE", plannedStart: new DateTime(2026, 9, 1), plannedEnd: new DateTime(2026, 9, 10)),
            TestData.Task(2, code: "TSK-0002", plannedStart: new DateTime(2026, 9, 11), plannedEnd: new DateTime(2026, 9, 20)),
        };
        var dependencies = new[] { TestData.Dependency(1, 2) };

        var issues = ScheduleAnalyzer.FindDependencyIssues(tasks, dependencies);

        Assert.DoesNotContain(issues, i => i.Level == ScheduleIssueLevel.Error);
    }

    [Fact]
    public void ラグ日数を考慮して判定する()
    {
        var tasks = new[]
        {
            TestData.Task(1, statusKind: "DONE", plannedStart: new DateTime(2026, 9, 1), plannedEnd: new DateTime(2026, 9, 10)),
            TestData.Task(2, code: "TSK-0002", plannedStart: new DateTime(2026, 9, 12), plannedEnd: new DateTime(2026, 9, 20)),
        };
        var dependencies = new[] { TestData.Dependency(1, 2, lag: 5) };

        var issues = ScheduleAnalyzer.FindDependencyIssues(tasks, dependencies);

        Assert.Contains(issues, i => i.Level == ScheduleIssueLevel.Error);
    }

    [Fact]
    public void 先行が未完了なのに後続が着手済みなら注意()
    {
        var tasks = new[]
        {
            TestData.Task(1, plannedStart: new DateTime(2026, 9, 1), plannedEnd: new DateTime(2026, 9, 10)),
            TestData.Task(2, code: "TSK-0002", plannedStart: new DateTime(2026, 9, 11), plannedEnd: new DateTime(2026, 9, 20),
                actualStart: new DateTime(2026, 9, 11)),
        };
        var dependencies = new[] { TestData.Dependency(1, 2) };

        var issues = ScheduleAnalyzer.FindDependencyIssues(tasks, dependencies);

        Assert.Contains(issues, i => i.Level == ScheduleIssueLevel.Warning);
    }

    [Theory]
    [InlineData("IN_PROGRESS", "2026-09-10", 11)]
    [InlineData("IN_PROGRESS", "2026-09-21", 0)]
    [InlineData("IN_PROGRESS", "2026-09-30", 0)]
    [InlineData("DONE", "2026-09-10", 0)]
    [InlineData("CANCELED", "2026-09-10", 0)]
    public void 遅延日数を計算する(string statusKind, string plannedEnd, int expected)
    {
        var task = TestData.Task(statusKind: statusKind,
            plannedStart: new DateTime(2026, 9, 1),
            plannedEnd: DateTime.Parse(plannedEnd));

        Assert.Equal(expected, ScheduleAnalyzer.CalculateDelayDays(task, TestData.Today));
    }

    [Fact]
    public void 予定日が無いタスクは遅延0()
    {
        var task = TestData.Task(plannedEnd: null);

        Assert.Equal(0, ScheduleAnalyzer.CalculateDelayDays(task, TestData.Today));
    }

    [Fact]
    public void 期限超過かつ未完了なら進捗健全性はエラー()
    {
        var task = TestData.Task(
            plannedStart: new DateTime(2026, 9, 1),
            plannedEnd: new DateTime(2026, 9, 10),
            progress: 80);

        Assert.Equal(ScheduleIssueLevel.Error, ScheduleAnalyzer.EvaluateProgressHealth(task, TestData.Today));
    }

    [Fact]
    public void 経過日数に対して進捗が不足していれば注意()
    {
        // 9/1～9/30 の予定で 9/21 時点。経過率はおよそ70%だが進捗は30%。
        var task = TestData.Task(
            plannedStart: new DateTime(2026, 9, 1),
            plannedEnd: new DateTime(2026, 9, 30),
            progress: 30);

        Assert.Equal(ScheduleIssueLevel.Warning, ScheduleAnalyzer.EvaluateProgressHealth(task, TestData.Today));
    }

    [Fact]
    public void 進捗が経過日数に追いついていれば指摘なし()
    {
        var task = TestData.Task(
            plannedStart: new DateTime(2026, 9, 1),
            plannedEnd: new DateTime(2026, 9, 30),
            progress: 75);

        Assert.Null(ScheduleAnalyzer.EvaluateProgressHealth(task, TestData.Today));
    }

    [Fact]
    public void 開始前のタスクは進捗健全性の判定対象外()
    {
        var task = TestData.Task(
            plannedStart: new DateTime(2026, 10, 1),
            plannedEnd: new DateTime(2026, 10, 31),
            progress: 0);

        Assert.Null(ScheduleAnalyzer.EvaluateProgressHealth(task, TestData.Today));
    }
}
