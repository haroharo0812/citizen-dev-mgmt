using CitizenDevMgmt.Core.Models;
using CitizenDevMgmt.Core.Repositories;

namespace CitizenDevMgmt.Tests.Database;

[Collection("database")]
public class TaskDatabaseTests
{
    private readonly DatabaseFixture _fixture;

    public TaskDatabaseTests(DatabaseFixture fixture) => _fixture = fixture;

    [Fact]
    public void マスタが投入されている()
    {
        Assert.Equal(8, _fixture.Services.Categories.Count);
        Assert.Equal(8, _fixture.Services.Statuses.Count);
        Assert.True(_fixture.Services.Users.Count >= 15);
        Assert.Equal(10, _fixture.Services.Departments.Count);
    }

    [Fact]
    public void タスクを登録して取得できる()
    {
        var task = _fixture.CreateTask("登録テスト");

        var loaded = _fixture.Services.Tasks.GetById(task.TaskId, _fixture.Admin.UserId);

        Assert.NotNull(loaded);
        Assert.Equal("登録テスト", loaded!.Title);
        Assert.Equal(_fixture.Services.Categories.First().CategoryName, loaded.CategoryName);
        Assert.NotNull(loaded.RowVersion);
    }

    [Fact]
    public void 登録時に履歴が記録される()
    {
        var task = _fixture.CreateTask("履歴テスト");

        var history = _fixture.Services.Tasks.GetHistory(task.TaskId);

        Assert.Single(history);
        Assert.Equal("INSERT", history[0].Operation);
    }

    [Fact]
    public void 更新すると変更項目が履歴に残る()
    {
        var task = _fixture.CreateTask("更新前");
        task.Title = "更新後";
        task.ProgressRate = 80;

        var result = _fixture.Services.Tasks.Save(task, _fixture.Admin, _fixture.Today);

        Assert.True(result.Success);
        var history = _fixture.Services.Tasks.GetHistory(task.TaskId);
        Assert.Contains(history, h => h.FieldName == "title" && h.NewValue == "更新後");
        Assert.Contains(history, h => h.FieldName == "progress_rate" && h.NewValue == "80");
    }

    [Fact]
    public void 状態を変更するとチャットに自動投稿される()
    {
        var task = _fixture.CreateTask("状態変更テスト");
        var released = _fixture.Services.Statuses.First(s => s.StatusCode == "RELEASED");
        task.StatusId = released.StatusId;
        task.StatusName = released.StatusName;
        task.ActualEndDate = _fixture.Today;

        _fixture.Services.Tasks.Save(task, _fixture.Admin, _fixture.Today);

        var comments = _fixture.Services.Comments.GetThread(task.TaskId, _fixture.Admin.UserId);
        Assert.Contains(comments, c => c.IsSystem && c.Body.Contains("リリース済"));
    }

    [Fact]
    public void 完了状態にすると進捗が100になる()
    {
        var task = _fixture.CreateTask("完了テスト", progress: 40);
        task.StatusId = _fixture.Services.Statuses.First(s => s.StatusCode == "RELEASED").StatusId;
        task.ActualEndDate = _fixture.Today;

        _fixture.Services.Tasks.Save(task, _fixture.Admin, _fixture.Today);

        var loaded = _fixture.Services.Tasks.GetById(task.TaskId, _fixture.Admin.UserId)!;
        Assert.Equal(100, loaded.ProgressRate);
    }

    [Fact]
    public void 入力エラーがあると保存されない()
    {
        var task = _fixture.CreateTask("検証テスト");
        var originalTitle = task.Title;
        task.Title = string.Empty;

        var result = _fixture.Services.Tasks.Save(task, _fixture.Admin, _fixture.Today);

        Assert.False(result.Success);
        Assert.Equal(originalTitle, _fixture.Services.Tasks.GetById(task.TaskId, _fixture.Admin.UserId)!.Title);
    }

    [Fact]
    public void 閲覧のみの利用者は保存できない()
    {
        var task = _fixture.CreateTask("権限テスト");
        task.Title = "閲覧者が変更";

        var result = _fixture.Services.Tasks.Save(task, _fixture.Viewer, _fixture.Today);

        Assert.False(result.Success);
        Assert.Contains("権限", result.Message);
    }

    [Fact]
    public void 重複するタスクコードは登録できない()
    {
        var existing = _fixture.CreateTask("コード重複テスト");
        var duplicate = new TaskItem
        {
            TaskCode = existing.TaskCode,
            Title = "重複",
            CategoryId = _fixture.Services.Categories.First().CategoryId,
            StatusId = _fixture.Services.Statuses.First().StatusId,
            Priority = 2,
            PlannedStartDate = _fixture.Today,
            PlannedEndDate = _fixture.Today.AddDays(3),
        };

        var result = _fixture.Services.Tasks.Save(duplicate, _fixture.Admin, _fixture.Today);

        Assert.False(result.Success);
        Assert.Contains("既に使用されています", result.Message);
    }

    [Fact]
    public void 他者が先に更新していると競合エラーになる()
    {
        var task = _fixture.CreateTask("競合テスト");
        var stale = _fixture.Services.Tasks.GetById(task.TaskId, _fixture.Admin.UserId)!;

        // 先に別の経路で更新して row_version を進める
        var fresh = _fixture.Services.Tasks.GetById(task.TaskId, _fixture.Admin.UserId)!;
        fresh.ProgressRate = 75;
        _fixture.Services.Tasks.Save(fresh, _fixture.Admin, _fixture.Today);

        stale.Title = "古い内容で上書き";
        Assert.Throws<ConcurrencyConflictException>(
            () => _fixture.Services.TasksRepository.Update(stale, _fixture.Admin.UserId));
    }

    [Fact]
    public void 子タスクがあると削除できない()
    {
        var parent = _fixture.CreateTask("親タスク");
        _fixture.CreateTask("子タスク", parentTaskId: parent.TaskId);

        var result = _fixture.Services.Tasks.Delete(parent.TaskId, _fixture.Admin);

        Assert.False(result.Success);
        Assert.Contains("子タスク", result.Message);
    }

    [Fact]
    public void 削除したタスクは一覧に出ない()
    {
        var task = _fixture.CreateTask("削除テスト");

        var result = _fixture.Services.Tasks.Delete(task.TaskId, _fixture.Admin);

        Assert.True(result.Success);
        Assert.Null(_fixture.Services.Tasks.GetById(task.TaskId, _fixture.Admin.UserId));
    }

    [Fact]
    public void 親タスクは子タスクから期間と工数を集計する()
    {
        var parent = _fixture.CreateTask("集計親", statusCode: "DEV");
        _fixture.CreateTask("子1", parentTaskId: parent.TaskId,
            plannedStart: new DateTime(2026, 5, 1), plannedEnd: new DateTime(2026, 5, 20),
            estimate: 20m, actual: 10m, progress: 100, statusCode: "RELEASED",
            actualStart: new DateTime(2026, 5, 1), actualEnd: new DateTime(2026, 5, 18));
        _fixture.CreateTask("子2", parentTaskId: parent.TaskId,
            plannedStart: new DateTime(2026, 6, 1), plannedEnd: new DateTime(2026, 6, 30),
            estimate: 30m, actual: 5m, progress: 50);

        var loaded = _fixture.Services.Tasks.GetById(parent.TaskId, _fixture.Admin.UserId)!;

        Assert.Equal(new DateTime(2026, 5, 1), loaded.PlannedStartDate);
        Assert.Equal(new DateTime(2026, 6, 30), loaded.PlannedEndDate);
        Assert.Equal(50m, loaded.EstimateHours);
        Assert.Equal(15m, loaded.ActualHours);
        Assert.Equal(70, loaded.ProgressRate); // (20*100 + 30*50) / 50
    }

    [Fact]
    public void 進捗だけを更新できる()
    {
        var task = _fixture.CreateTask("進捗更新", progress: 20);

        var result = _fixture.Services.Tasks.UpdateProgress(task.TaskId, 65, _fixture.Admin);

        Assert.True(result.Success);
        Assert.Equal(65, _fixture.Services.Tasks.GetById(task.TaskId, _fixture.Admin.UserId)!.ProgressRate);
    }

    [Fact]
    public void 範囲外の進捗は更新できない()
    {
        var task = _fixture.CreateTask("進捗エラー");

        var result = _fixture.Services.Tasks.UpdateProgress(task.TaskId, 130, _fixture.Admin);

        Assert.False(result.Success);
    }

    [Fact]
    public void 遅延日数がビューで計算される()
    {
        var task = _fixture.CreateTask("遅延テスト",
            plannedStart: DateTime.Today.AddDays(-20),
            plannedEnd: DateTime.Today.AddDays(-5),
            statusCode: "DEV");

        var loaded = _fixture.Services.Tasks.GetById(task.TaskId, _fixture.Admin.UserId)!;

        Assert.Equal(5, loaded.DelayDays);
        Assert.True(loaded.IsDelayed);
    }

    [Fact]
    public void 完了済みタスクは遅延に数えない()
    {
        var task = _fixture.CreateTask("完了済み遅延なし",
            plannedStart: DateTime.Today.AddDays(-20),
            plannedEnd: DateTime.Today.AddDays(-5),
            statusCode: "RELEASED",
            actualStart: DateTime.Today.AddDays(-20),
            actualEnd: DateTime.Today.AddDays(-1));

        var loaded = _fixture.Services.Tasks.GetById(task.TaskId, _fixture.Admin.UserId)!;

        Assert.Equal(0, loaded.DelayDays);
    }

    [Fact]
    public void タスクコードが自動採番される()
    {
        var code1 = _fixture.Services.Tasks.GenerateTaskCode();

        Assert.StartsWith("TSK-", code1);
        Assert.False(_fixture.Services.TasksRepository.ExistsTaskCode(code1));
    }
}

[Collection("database")]
public class TaskSearchTests
{
    private readonly DatabaseFixture _fixture;

    public TaskSearchTests(DatabaseFixture fixture) => _fixture = fixture;

    [Fact]
    public void キーワードで絞り込める()
    {
        var keyword = "検索用" + Guid.NewGuid().ToString("N")[..6];
        _fixture.CreateTask(keyword + "のタスク");

        var found = _fixture.Services.Tasks.Search(
            new TaskSearchCondition { Keyword = keyword }, _fixture.Admin.UserId);

        Assert.Single(found);
    }

    [Fact]
    public void カテゴリで絞り込める()
    {
        var category = _fixture.Services.Categories[3];
        var task = _fixture.CreateTask("カテゴリ絞り込み", categoryId: category.CategoryId);

        var found = _fixture.Services.Tasks.Search(
            new TaskSearchCondition { CategoryId = category.CategoryId }, _fixture.Admin.UserId);

        Assert.Contains(found, t => t.TaskId == task.TaskId);
        Assert.All(found, t => Assert.Equal(category.CategoryId, t.CategoryId));
    }

    [Fact]
    public void 完了と中止を除外できる()
    {
        _fixture.CreateTask("完了タスク", statusCode: "RELEASED", actualEnd: _fixture.Today);

        var found = _fixture.Services.Tasks.Search(
            new TaskSearchCondition { ExcludeClosed = true }, _fixture.Admin.UserId);

        Assert.All(found, t => Assert.False(t.IsClosed));
    }

    [Fact]
    public void 遅延タスクだけを抽出できる()
    {
        _fixture.CreateTask("遅延抽出",
            plannedStart: DateTime.Today.AddDays(-30),
            plannedEnd: DateTime.Today.AddDays(-3));

        var found = _fixture.Services.Tasks.Search(
            new TaskSearchCondition { OnlyDelayed = true }, _fixture.Admin.UserId);

        Assert.NotEmpty(found);
        Assert.All(found, t => Assert.True(t.DelayDays > 0));
    }

    [Fact]
    public void 担当者で絞り込める()
    {
        var task = _fixture.CreateTask("担当者絞り込み", assigneeUserId: _fixture.Reviewer.UserId);

        var found = _fixture.Services.Tasks.Search(
            new TaskSearchCondition { AssigneeUserId = _fixture.Reviewer.UserId }, _fixture.Admin.UserId);

        Assert.Contains(found, t => t.TaskId == task.TaskId);
        Assert.All(found, t => Assert.Equal(_fixture.Reviewer.UserId, t.AssigneeUserId));
    }

    [Fact]
    public void アプリで絞り込める()
    {
        var app = _fixture.CreateApp("絞り込み用アプリ");
        _fixture.CreateTask("アプリのタスク", appId: app.AppId);

        var found = _fixture.Services.Tasks.Search(
            new TaskSearchCondition { AppId = app.AppId }, _fixture.Admin.UserId);

        Assert.Single(found);
        Assert.Equal(app.AppName, found[0].AppName);
    }

    [Fact]
    public void 期間で絞り込める()
    {
        var task = _fixture.CreateTask("期間絞り込み",
            plannedStart: new DateTime(2026, 2, 1), plannedEnd: new DateTime(2026, 2, 28));

        var inRange = _fixture.Services.Tasks.Search(
            new TaskSearchCondition { PlannedFrom = new DateTime(2026, 2, 1), PlannedTo = new DateTime(2026, 2, 28) },
            _fixture.Admin.UserId);
        var outOfRange = _fixture.Services.Tasks.Search(
            new TaskSearchCondition { PlannedFrom = new DateTime(2026, 4, 1), PlannedTo = new DateTime(2026, 4, 30) },
            _fixture.Admin.UserId);

        Assert.Contains(inRange, t => t.TaskId == task.TaskId);
        Assert.DoesNotContain(outOfRange, t => t.TaskId == task.TaskId);
    }

    [Fact]
    public void 親タスクを除外できる()
    {
        var parent = _fixture.CreateTask("除外対象の親");
        _fixture.CreateTask("子", parentTaskId: parent.TaskId);

        var found = _fixture.Services.Tasks.Search(
            new TaskSearchCondition { ExcludeParents = true }, _fixture.Admin.UserId);

        Assert.DoesNotContain(found, t => t.TaskId == parent.TaskId);
        Assert.All(found, t => Assert.NotNull(t.ParentTaskId));
    }

    [Fact]
    public void 条件なしなら全件返る()
    {
        _fixture.CreateTask("全件テスト");

        var found = _fixture.Services.Tasks.Search(new TaskSearchCondition(), _fixture.Admin.UserId);

        Assert.NotEmpty(found);
    }
}

[Collection("database")]
public class DependencyDatabaseTests
{
    private readonly DatabaseFixture _fixture;

    public DependencyDatabaseTests(DatabaseFixture fixture) => _fixture = fixture;

    [Fact]
    public void 依存関係を登録して取得できる()
    {
        var pre = _fixture.CreateTask("先行");
        var suc = _fixture.CreateTask("後続");

        var result = _fixture.Services.Tasks.AddDependency(pre.TaskId, suc.TaskId, "FS", 0, _fixture.Admin);

        Assert.True(result.Success);
        var dependencies = _fixture.Services.Tasks.GetDependenciesOf(suc.TaskId);
        Assert.Single(dependencies);
        Assert.Equal(pre.TaskId, dependencies[0].PredecessorTaskId);
    }

    [Fact]
    public void 同じ組み合わせは二重登録できない()
    {
        var pre = _fixture.CreateTask("先行2");
        var suc = _fixture.CreateTask("後続2");
        _fixture.Services.Tasks.AddDependency(pre.TaskId, suc.TaskId, "FS", 0, _fixture.Admin);

        var result = _fixture.Services.Tasks.AddDependency(pre.TaskId, suc.TaskId, "FS", 0, _fixture.Admin);

        Assert.False(result.Success);
    }

    [Fact]
    public void 循環する依存関係は登録できない()
    {
        var a = _fixture.CreateTask("循環A");
        var b = _fixture.CreateTask("循環B");
        var c = _fixture.CreateTask("循環C");
        _fixture.Services.Tasks.AddDependency(a.TaskId, b.TaskId, "FS", 0, _fixture.Admin);
        _fixture.Services.Tasks.AddDependency(b.TaskId, c.TaskId, "FS", 0, _fixture.Admin);

        var result = _fixture.Services.Tasks.AddDependency(c.TaskId, a.TaskId, "FS", 0, _fixture.Admin);

        Assert.False(result.Success);
        Assert.Contains("循環", result.Message);
    }

    [Fact]
    public void 依存関係を削除できる()
    {
        var pre = _fixture.CreateTask("削除用先行");
        var suc = _fixture.CreateTask("削除用後続");
        var result = _fixture.Services.Tasks.AddDependency(pre.TaskId, suc.TaskId, "FS", 0, _fixture.Admin);

        _fixture.Services.Tasks.RemoveDependency(result.TaskId);

        Assert.Empty(_fixture.Services.Tasks.GetDependenciesOf(suc.TaskId));
    }
}
