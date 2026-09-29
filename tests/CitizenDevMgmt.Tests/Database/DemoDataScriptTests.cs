using CitizenDevMgmt.Core.Data;
using CitizenDevMgmt.Core.Models;
using CitizenDevMgmt.Core.Services;

namespace CitizenDevMgmt.Tests.Database;

/// <summary>
/// db フォルダの3スクリプト（スキーマ／マスタ／デモデータ）を専用データベースへ通しで流し、
/// 投入結果が画面から扱える状態になっているかを検証する。
/// </summary>
public sealed class DemoDataFixture : IDisposable
{
    public const string DatabaseName = "CitizenDevMgmtDb_Demo_Test";

    public DemoDataFixture()
    {
        var scriptDirectory = SqlScriptRunner.FindScriptDirectory();
        foreach (var script in new[] { "01_schema.sql", "02_seed_master.sql", "03_seed_demo.sql" })
        {
            SqlScriptRunner.Run(Path.Combine(scriptDirectory, script), DatabaseName);
        }

        var connectionString =
            $@"Server=.\SQLEXPRESS;Database={DatabaseName};Trusted_Connection=True;TrustServerCertificate=True;Encrypt=False;";
        Services = new AppServices(new AppConfig { ConnectionString = connectionString });
        Services.CurrentUser = Services.Masters.GetUserByLogin("yamada");
    }

    public AppServices Services { get; }

    public void Dispose()
    {
    }
}

public class DemoDataScriptTests : IClassFixture<DemoDataFixture>
{
    private readonly DemoDataFixture _fixture;

    public DemoDataScriptTests(DemoDataFixture fixture) => _fixture = fixture;

    private AppServices Services => _fixture.Services;

    [Fact]
    public void デモデータのアプリとタスクが投入される()
    {
        Assert.Equal(12, Services.Apps.GetAll().Count);
        Assert.True(Services.Tasks.Search(new TaskSearchCondition(), Services.CurrentUserId).Count >= 100);
    }

    [Fact]
    public void 採番されたIDは1から始まる()
    {
        // 空テーブルへの DBCC CHECKIDENT RESEED は指定値がそのまま使われるため、
        // 0 を指定すると「未登録(0)」と区別できないタスク・アプリが生まれてしまう。
        Assert.Equal(1, Services.Database.ExecuteScalar<int>("SELECT MIN(app_id) FROM dbo.t_app;"));
        Assert.Equal(1, Services.Database.ExecuteScalar<int>("SELECT MIN(task_id) FROM dbo.t_task;"));
        Assert.Equal(1L, Services.Database.ExecuteScalar<long>("SELECT MIN(comment_id) FROM dbo.t_task_comment;"));
        Assert.Equal(1L, Services.Database.ExecuteScalar<long>("SELECT MIN(history_id) FROM dbo.t_task_history;"));
    }

    [Fact]
    public void すべてのタスクに目的別カテゴリが設定されている()
    {
        var tasks = Services.Tasks.Search(new TaskSearchCondition(), Services.CurrentUserId);

        Assert.All(tasks, t => Assert.True(t.CategoryId > 0));
        Assert.All(tasks, t => Assert.False(string.IsNullOrEmpty(t.CategoryName)));
    }

    [Fact]
    public void 目的別カテゴリが偏らず使われている()
    {
        var rows = Services.Reports.GetCategorySummary(null);

        Assert.Equal(8, rows.Count);
        Assert.All(rows, r => Assert.True(r.TotalCount > 0, $"{r.CategoryName} のタスクが0件です"));
    }

    [Fact]
    public void ガントチャートに必要な予定日が揃っている()
    {
        var tasks = Services.Tasks.Search(new TaskSearchCondition(), Services.CurrentUserId);

        Assert.All(tasks, t => Assert.NotNull(t.PlannedStartDate));
        Assert.All(tasks, t => Assert.NotNull(t.PlannedEndDate));
        Assert.All(tasks, t => Assert.True(t.PlannedStartDate <= t.PlannedEndDate));
    }

    [Fact]
    public void 依存関係とマイルストーンが登録されている()
    {
        var dependencies = Services.Tasks.GetAllDependencies();
        var tasks = Services.Tasks.Search(new TaskSearchCondition(), Services.CurrentUserId);

        Assert.True(dependencies.Count >= 60);
        Assert.True(tasks.Count(t => t.IsMilestone) >= 10);
    }

    [Fact]
    public void 依存関係に循環が無い()
    {
        var dependencies = Services.Tasks.GetAllDependencies();

        foreach (var dependency in dependencies)
        {
            var others = dependencies.Where(d => d.DependencyId != dependency.DependencyId).ToList();
            Assert.False(
                ScheduleAnalyzer.WouldCreateCycle(others, dependency.PredecessorTaskId, dependency.SuccessorTaskId),
                $"{dependency.PredecessorCode} → {dependency.SuccessorCode} が循環しています");
        }
    }

    [Fact]
    public void 起票日が複数の月に分散している()
    {
        var tasks = Services.Tasks.Search(new TaskSearchCondition(), Services.CurrentUserId);

        var months = tasks.Select(t => new { t.CreatedAt.Year, t.CreatedAt.Month }).Distinct().Count();

        Assert.True(months >= 6, $"起票月が {months} か月分しかありません（月別集計が意味を持ちません）");
    }

    [Fact]
    public void 月別開発状況が組み立てられる()
    {
        var year = DateTime.Today.Year;

        var (months, categories, tasks) = Services.BuildMonthlyReport(year);

        Assert.Equal(12, months.Count);
        Assert.Equal(8, categories.Count);
        Assert.True(tasks.Count > 0);
        Assert.True(months.Sum(m => m.CompletedCount) > 0);
        Assert.True(months.Sum(m => m.PlannedHours) > 0);
    }

    [Fact]
    public void チャットと既読情報が投入されている()
    {
        var tasksWithChat = Services.Tasks
            .Search(new TaskSearchCondition(), Services.CurrentUserId)
            .Where(t => t.CommentCount > 0)
            .ToList();

        Assert.True(tasksWithChat.Count >= 5);

        var thread = Services.Comments.GetThread(tasksWithChat[0].TaskId, Services.CurrentUserId);
        Assert.NotEmpty(thread);
        Assert.All(thread, c => Assert.False(string.IsNullOrWhiteSpace(c.Body)));
    }

    [Fact]
    public void 進行中と完了と遅延のタスクが揃っている()
    {
        var tasks = Services.Tasks.Search(new TaskSearchCondition(), Services.CurrentUserId);

        Assert.Contains(tasks, t => t.Kind == StatusKind.InProgress);
        Assert.Contains(tasks, t => t.Kind == StatusKind.Done);
        Assert.Contains(tasks, t => t.Kind == StatusKind.NotStarted);
        Assert.Contains(tasks, t => t.DelayDays > 0);
    }

    [Fact]
    public void 親タスクの進捗が子タスクから集計されている()
    {
        var tasks = Services.Tasks.Search(new TaskSearchCondition(), Services.CurrentUserId);
        var parents = tasks.Where(t => t.ParentTaskId is null && t.AppId is not null).ToList();

        Assert.NotEmpty(parents);
        foreach (var parent in parents)
        {
            var children = tasks.Where(t => t.ParentTaskId == parent.TaskId).ToList();
            if (children.Count == 0)
            {
                continue;
            }

            Assert.Equal(children.Sum(c => c.EstimateHours), parent.EstimateHours);
            Assert.Equal(children.Min(c => c.PlannedStartDate), parent.PlannedStartDate);
            Assert.Equal(children.Max(c => c.PlannedEndDate), parent.PlannedEndDate);
        }
    }

    [Fact]
    public void デモデータでログインできる()
    {
        Assert.True(Services.Auth.Authenticate("admin", "Passw0rd!").Success);
        Assert.True(Services.Auth.Authenticate("suzuki", "Passw0rd!").Success);
        Assert.False(Services.Auth.Authenticate("suzuki", "badpassword").Success);
    }
}
