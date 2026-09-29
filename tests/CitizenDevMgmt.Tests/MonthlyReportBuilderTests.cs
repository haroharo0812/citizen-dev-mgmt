using CitizenDevMgmt.Core.Models;
using CitizenDevMgmt.Core.Services;

namespace CitizenDevMgmt.Tests;

public class MonthlyReportBuilderTests
{
    private const int Year = 2026;
    private static readonly DateTime Today = new(2026, 9, 21);

    private static List<TaskItem> Tasks() => new()
    {
        // 3月に起票・着手し、4月に完了
        TestData.Task(1, code: "T1", statusKind: "DONE",
            createdAt: new DateTime(2026, 3, 2),
            plannedStart: new DateTime(2026, 3, 10), plannedEnd: new DateTime(2026, 4, 10),
            actualStart: new DateTime(2026, 3, 12), actualEnd: new DateTime(2026, 4, 8),
            estimate: 32m, actual: 30m, parentTaskId: 10),

        // 8月に起票・着手し、未完了（基準日時点で仕掛）
        TestData.Task(2, code: "T2", statusKind: "IN_PROGRESS",
            createdAt: new DateTime(2026, 8, 3),
            plannedStart: new DateTime(2026, 8, 10), plannedEnd: new DateTime(2026, 9, 10),
            actualStart: new DateTime(2026, 8, 12),
            estimate: 32m, actual: 12m, parentTaskId: 10),

        // 10月に着手予定（未着手）
        TestData.Task(3, code: "T3", statusKind: "NOT_STARTED",
            createdAt: new DateTime(2026, 9, 18),
            plannedStart: new DateTime(2026, 10, 1), plannedEnd: new DateTime(2026, 10, 31),
            estimate: 31m, actual: 0m, parentTaskId: 10),

        // アプリのサマリ行（集計対象外）
        TestData.Task(10, code: "APP-001-P", statusKind: "IN_PROGRESS",
            createdAt: new DateTime(2026, 3, 1),
            plannedStart: new DateTime(2026, 3, 10), plannedEnd: new DateTime(2026, 10, 31),
            actualStart: new DateTime(2026, 3, 12), estimate: 95m, actual: 42m, parentTaskId: null, appId: 1),
    };

    private static MonthlyStatusRow Month(List<MonthlyStatusRow> rows, int month) => rows.First(r => r.Month == month);

    [Fact]
    public void 月別行は12か月分生成される()
    {
        var rows = MonthlyReportBuilder.Build(Tasks(), Year, null, Today);

        Assert.Equal(12, rows.Count);
        Assert.Equal(Enumerable.Range(1, 12), rows.Select(r => r.Month));
    }

    [Fact]
    public void 子タスクを持つサマリ行は集計対象から除外される()
    {
        var tasks = Tasks();
        var summaryIds = MonthlyReportBuilder.CollectSummaryTaskIds(tasks);

        Assert.Contains(10, summaryIds);
        Assert.False(MonthlyReportBuilder.IsDetailTask(tasks.First(t => t.TaskId == 10), summaryIds));
        Assert.True(MonthlyReportBuilder.IsDetailTask(tasks.First(t => t.TaskId == 1), summaryIds));
        Assert.Equal(3, MonthlyReportBuilder.DetailTasks(tasks).Count);
    }

    [Fact]
    public void 子を持たないタスクはアプリ配下でも明細として扱う()
    {
        var standalone = new List<TaskItem>
        {
            TestData.Task(20, appId: 1, parentTaskId: null),
            TestData.Task(21, appId: null, parentTaskId: null),
        };

        Assert.Equal(2, MonthlyReportBuilder.DetailTasks(standalone).Count);
    }

    [Fact]
    public void 起票件数は登録日の月に計上される()
    {
        var rows = MonthlyReportBuilder.Build(Tasks(), Year, null, Today);

        Assert.Equal(1, Month(rows, 3).CreatedCount);
        Assert.Equal(1, Month(rows, 8).CreatedCount);
        Assert.Equal(1, Month(rows, 9).CreatedCount);
        Assert.Equal(0, Month(rows, 4).CreatedCount);
    }

    [Fact]
    public void 着手件数と完了件数は実績日で計上される()
    {
        var rows = MonthlyReportBuilder.Build(Tasks(), Year, null, Today);

        Assert.Equal(1, Month(rows, 3).StartedCount);
        Assert.Equal(1, Month(rows, 8).StartedCount);
        Assert.Equal(1, Month(rows, 4).CompletedCount);
        Assert.Equal(0, Month(rows, 3).CompletedCount);
    }

    [Fact]
    public void 実績工数は完了した月に計上される()
    {
        var rows = MonthlyReportBuilder.Build(Tasks(), Year, null, Today);

        Assert.Equal(30m, Month(rows, 4).ActualHours);
        Assert.Equal(0m, Month(rows, 3).ActualHours);
    }

    [Fact]
    public void 月末仕掛は着手済みで未完了のタスクを数える()
    {
        var rows = MonthlyReportBuilder.Build(Tasks(), Year, null, Today);

        Assert.Equal(1, Month(rows, 3).InProgressAtEnd);  // T1 が仕掛
        Assert.Equal(0, Month(rows, 5).InProgressAtEnd);  // T1 は4月に完了済み
        Assert.Equal(1, Month(rows, 8).InProgressAtEnd);  // T2 が仕掛
    }

    [Fact]
    public void 当月は基準日時点で仕掛と遅延を数える()
    {
        var rows = MonthlyReportBuilder.Build(Tasks(), Year, null, Today);
        var september = Month(rows, 9);

        Assert.False(september.IsFuture);
        Assert.Equal(1, september.InProgressAtEnd);   // T2 は未完了
        Assert.Equal(1, september.DelayedAtEnd);      // T2 の予定終了は9/10
    }

    [Fact]
    public void 基準日より後の月は仕掛と遅延を集計しない()
    {
        var rows = MonthlyReportBuilder.Build(Tasks(), Year, null, Today);
        var october = Month(rows, 10);

        Assert.True(october.IsFuture);
        Assert.Equal(0, october.InProgressAtEnd);
        Assert.Equal(0, october.DelayedAtEnd);
    }

    [Fact]
    public void 予定工数は予定期間の日数で按分される()
    {
        var task = TestData.Task(1,
            plannedStart: new DateTime(2026, 3, 1), plannedEnd: new DateTime(2026, 4, 30),
            estimate: 61m, parentTaskId: 10);

        var march = MonthlyReportBuilder.ProrateHours(task, new DateTime(2026, 3, 1), new DateTime(2026, 3, 31));
        var april = MonthlyReportBuilder.ProrateHours(task, new DateTime(2026, 4, 1), new DateTime(2026, 4, 30));

        Assert.Equal(31m, march);
        Assert.Equal(30m, april);
        Assert.Equal(61m, march + april);
    }

    [Fact]
    public void 期間が重ならない月の按分は0()
    {
        var task = TestData.Task(1,
            plannedStart: new DateTime(2026, 3, 1), plannedEnd: new DateTime(2026, 3, 31),
            estimate: 31m);

        Assert.Equal(0m, MonthlyReportBuilder.ProrateHours(task, new DateTime(2026, 5, 1), new DateTime(2026, 5, 31)));
    }

    [Fact]
    public void 予定日や工数が無ければ按分しない()
    {
        var noDate = TestData.Task(1, plannedStart: null, plannedEnd: null, estimate: 10m);
        var noHours = TestData.Task(2, plannedStart: new DateTime(2026, 3, 1), plannedEnd: new DateTime(2026, 3, 31), estimate: 0m);

        Assert.Equal(0m, MonthlyReportBuilder.ProrateHours(noDate, new DateTime(2026, 3, 1), new DateTime(2026, 3, 31)));
        Assert.Equal(0m, MonthlyReportBuilder.ProrateHours(noHours, new DateTime(2026, 3, 1), new DateTime(2026, 3, 31)));
    }

    [Fact]
    public void アプリのリリース件数を月別に反映する()
    {
        var released = new Dictionary<int, int> { [4] = 2, [7] = 1 };

        var rows = MonthlyReportBuilder.Build(Tasks(), Year, released, Today);

        Assert.Equal(2, Month(rows, 4).ReleasedAppCount);
        Assert.Equal(1, Month(rows, 7).ReleasedAppCount);
        Assert.Equal(0, Month(rows, 5).ReleasedAppCount);
    }

    [Fact]
    public void 完了率は完了件数と起票件数から求まる()
    {
        var row = new MonthlyStatusRow { Year = Year, Month = 4, CreatedCount = 4, CompletedCount = 1 };

        Assert.Equal(25m, row.CompletionRatio);
        Assert.Equal(0m, new MonthlyStatusRow().CompletionRatio);
    }

    [Fact]
    public void カテゴリ別に月別件数が集計される()
    {
        var categories = new[]
        {
            TestData.Category(1, "業務効率化・自動化"),
            TestData.Category(2, "内部統制・ガバナンス", order: 20),
        };
        var tasks = Tasks();
        tasks.First(t => t.TaskId == 2).CategoryId = 2;

        var rows = MonthlyReportBuilder.BuildCategoryMatrix(tasks, Year, categories);

        var efficiency = rows.First(r => r.CategoryId == 1);
        var governance = rows.First(r => r.CategoryId == 2);

        Assert.Equal(2, efficiency.TotalCount);          // T1・T3
        Assert.Equal(1, efficiency.MonthlyCounts[3]);    // T1 は3月開始
        Assert.Equal(1, efficiency.MonthlyCounts[10]);   // T3 は10月開始
        Assert.Equal(1, governance.TotalCount);
        Assert.Equal(1, governance.MonthlyCounts[8]);
    }

    [Fact]
    public void カテゴリ別に状態の内訳が数えられる()
    {
        var categories = new[] { TestData.Category(1, "業務効率化・自動化") };

        var rows = MonthlyReportBuilder.BuildCategoryMatrix(Tasks(), Year, categories);
        var row = rows.Single();

        Assert.Equal(3, row.TotalCount);
        Assert.Equal(1, row.DoneCount);
        Assert.Equal(1, row.InProgressCount);
        Assert.Equal(1, row.NotStartedCount);
        Assert.Equal(33.3m, row.DoneRatio);
    }
}
