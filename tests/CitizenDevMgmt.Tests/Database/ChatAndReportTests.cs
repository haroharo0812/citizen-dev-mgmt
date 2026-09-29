using CitizenDevMgmt.Core.Models;
using CitizenDevMgmt.Core.Services;

namespace CitizenDevMgmt.Tests.Database;

[Collection("database")]
public class ChatDatabaseTests
{
    private readonly DatabaseFixture _fixture;

    public ChatDatabaseTests(DatabaseFixture fixture) => _fixture = fixture;

    [Fact]
    public void チャットを投稿して取得できる()
    {
        var task = _fixture.CreateTask("チャット投稿");

        var result = _fixture.Services.Comments.Post(task.TaskId, _fixture.Developer, "着手しました。");

        Assert.True(result.Success);
        var thread = _fixture.Services.Comments.GetThread(task.TaskId, _fixture.Developer.UserId);
        Assert.Single(thread);
        Assert.Equal("着手しました。", thread[0].Body);
        Assert.Equal(_fixture.Developer.UserName, thread[0].UserName);
    }

    [Fact]
    public void 空の投稿はできない()
    {
        var task = _fixture.CreateTask("空投稿");

        var result = _fixture.Services.Comments.Post(task.TaskId, _fixture.Developer, "   ");

        Assert.False(result.Success);
    }

    [Fact]
    public void 閲覧のみの利用者は投稿できない()
    {
        var task = _fixture.CreateTask("閲覧者投稿");

        var result = _fixture.Services.Comments.Post(task.TaskId, _fixture.Viewer, "投稿します");

        Assert.False(result.Success);
        Assert.Contains("閲覧のみ", result.Message);
    }

    [Fact]
    public void 上限文字数を超える投稿はできない()
    {
        var task = _fixture.CreateTask("長文投稿");

        var result = _fixture.Services.Comments.Post(task.TaskId, _fixture.Developer,
            new string('あ', CommentService.MaxBodyLength + 1));

        Assert.False(result.Success);
    }

    [Fact]
    public void 他人の投稿は編集できない()
    {
        var task = _fixture.CreateTask("編集権限");
        var posted = _fixture.Services.Comments.Post(task.TaskId, _fixture.Developer, "開発者の投稿");

        var result = _fixture.Services.Comments.Edit(posted.CommentId, _fixture.Reviewer, "書き換え");

        Assert.False(result.Success);
    }

    [Fact]
    public void 自分の投稿は編集できて編集済みになる()
    {
        var task = _fixture.CreateTask("自分の投稿編集");
        var posted = _fixture.Services.Comments.Post(task.TaskId, _fixture.Developer, "最初の内容");

        var result = _fixture.Services.Comments.Edit(posted.CommentId, _fixture.Developer, "修正後の内容");

        Assert.True(result.Success);
        var thread = _fixture.Services.Comments.GetThread(task.TaskId, _fixture.Developer.UserId);
        Assert.Equal("修正後の内容", thread[0].Body);
        Assert.True(thread[0].IsEdited);
    }

    [Fact]
    public void 管理者は他人の投稿を削除できる()
    {
        var task = _fixture.CreateTask("投稿削除");
        var posted = _fixture.Services.Comments.Post(task.TaskId, _fixture.Developer, "削除される投稿");

        var result = _fixture.Services.Comments.Delete(posted.CommentId, _fixture.Admin);

        Assert.True(result.Success);
        Assert.Empty(_fixture.Services.Comments.GetThread(task.TaskId, _fixture.Admin.UserId));
    }

    [Fact]
    public void 他人の投稿は未読として数えられる()
    {
        var task = _fixture.CreateTask("未読カウント");
        _fixture.Services.Comments.Post(task.TaskId, _fixture.Developer, "1件目");
        _fixture.Services.Comments.Post(task.TaskId, _fixture.Developer, "2件目");

        var unread = _fixture.Services.Comments.GetUnreadCounts(_fixture.Reviewer.UserId);

        Assert.Equal(2, unread[task.TaskId]);
    }

    [Fact]
    public void 自分の投稿は未読にならない()
    {
        var task = _fixture.CreateTask("自分の投稿は既読");
        _fixture.Services.Comments.Post(task.TaskId, _fixture.Developer, "自分の投稿");

        var unread = _fixture.Services.Comments.GetUnreadCounts(_fixture.Developer.UserId);

        Assert.False(unread.ContainsKey(task.TaskId));
    }

    [Fact]
    public void 既読にすると未読が消える()
    {
        var task = _fixture.CreateTask("既読処理");
        _fixture.Services.Comments.Post(task.TaskId, _fixture.Developer, "確認してください");

        _fixture.Services.Comments.MarkAsRead(task.TaskId, _fixture.Reviewer.UserId);

        var unread = _fixture.Services.Comments.GetUnreadCounts(_fixture.Reviewer.UserId);
        Assert.False(unread.ContainsKey(task.TaskId));
    }

    [Fact]
    public void 既読後の新しい投稿だけが未読になる()
    {
        var task = _fixture.CreateTask("既読後の投稿");
        _fixture.Services.Comments.Post(task.TaskId, _fixture.Developer, "1件目");
        _fixture.Services.Comments.MarkAsRead(task.TaskId, _fixture.Reviewer.UserId);
        _fixture.Services.Comments.Post(task.TaskId, _fixture.Developer, "2件目");

        var thread = _fixture.Services.Comments.GetThread(task.TaskId, _fixture.Reviewer.UserId);

        Assert.False(thread[0].IsUnread);
        Assert.True(thread[1].IsUnread);
    }

    [Fact]
    public void タスク一覧に未読件数が反映される()
    {
        var task = _fixture.CreateTask("一覧の未読件数");
        _fixture.Services.Comments.Post(task.TaskId, _fixture.Developer, "未読になる投稿");

        var loaded = _fixture.Services.Tasks.GetById(task.TaskId, _fixture.Reviewer.UserId)!;

        Assert.Equal(1, loaded.UnreadCommentCount);
        Assert.Equal(1, loaded.CommentCount);
    }

    [Fact]
    public void 直近のチャットをタスク情報付きで取得できる()
    {
        var task = _fixture.CreateTask("直近チャット");
        _fixture.Services.Comments.Post(task.TaskId, _fixture.Developer, "最新の投稿です");

        var recent = _fixture.Services.Comments.GetRecent(5);

        Assert.NotEmpty(recent);
        Assert.Contains(recent, r => r.TaskCode == task.TaskCode);
    }
}

[Collection("database")]
public class AuthDatabaseTests
{
    private readonly DatabaseFixture _fixture;

    public AuthDatabaseTests(DatabaseFixture fixture) => _fixture = fixture;

    [Fact]
    public void 正しいパスワードでログインできる()
    {
        var result = _fixture.Services.Auth.Authenticate("yamada", "Passw0rd!");

        Assert.True(result.Success);
        Assert.Equal("山田 健一", result.User!.UserName);
        Assert.Equal(UserRole.Pm, result.User.Role);
    }

    [Fact]
    public void SQL側で作られたハッシュとアプリ側の計算結果が一致する()
    {
        // 02_seed_master.sql は HASHBYTES('SHA2_256', nvarchar) でハッシュを作る。
        // C# 側は Encoding.Unicode で同じ計算を行うため一致しなければならない。
        var info = _fixture.Services.Masters.GetPasswordInfo("yamada");

        Assert.Equal(info.Hash, AuthService.ComputeHash(info.Salt!, "Passw0rd!"));
    }

    [Fact]
    public void 誤ったパスワードでは失敗する()
    {
        var result = _fixture.Services.Auth.Authenticate("yamada", "wrong-password");

        Assert.False(result.Success);
        Assert.Null(result.User);
    }

    [Fact]
    public void 存在しないログインIDでは失敗する()
    {
        var result = _fixture.Services.Auth.Authenticate("not-exists", "Passw0rd!");

        Assert.False(result.Success);
    }

    [Fact]
    public void パスワードを変更すると新しいパスワードでログインできる()
    {
        var user = _fixture.Services.Masters.GetUserByLogin("kato")!;

        var changed = _fixture.Services.Auth.ChangePassword(user, "Passw0rd!", "NewPassw0rd!");

        Assert.True(changed.Success);
        Assert.True(_fixture.Services.Auth.Authenticate("kato", "NewPassw0rd!").Success);

        // 後続テストのために戻す
        _fixture.Services.Auth.ChangePassword(user, "NewPassw0rd!", "Passw0rd!");
    }

    [Fact]
    public void 短すぎるパスワードには変更できない()
    {
        var user = _fixture.Services.Masters.GetUserByLogin("ito")!;

        var result = _fixture.Services.Auth.ChangePassword(user, "Passw0rd!", "short");

        Assert.False(result.Success);
    }
}

[Collection("database")]
public class ReportDatabaseTests
{
    private readonly DatabaseFixture _fixture;

    public ReportDatabaseTests(DatabaseFixture fixture) => _fixture = fixture;

    [Fact]
    public void ダッシュボードの集計が取得できる()
    {
        _fixture.CreateTask("集計対象", statusCode: "DEV");

        var summary = _fixture.Services.Reports.GetDashboardSummary(_fixture.Admin.UserId, _fixture.Today);

        Assert.True(summary.TotalTaskCount > 0);
        Assert.Equal(summary.TotalTaskCount,
            summary.NotStartedCount + summary.InProgressCount + summary.DoneCount
            + summary.SuspendedCount + summary.CanceledCount);
    }

    [Fact]
    public void 自分の担当件数と未読件数が取得できる()
    {
        var task = _fixture.CreateTask("自分の担当", assigneeUserId: _fixture.Reviewer.UserId);
        _fixture.Services.Comments.Post(task.TaskId, _fixture.Developer, "レビューをお願いします");

        var summary = _fixture.Services.Reports.GetDashboardSummary(_fixture.Reviewer.UserId, _fixture.Today);

        Assert.True(summary.MyTaskCount > 0);
        Assert.True(summary.MyUnreadCommentCount > 0);
    }

    [Fact]
    public void カテゴリ別集計はマスタの全カテゴリを返す()
    {
        var expected = _fixture.Services.Masters.GetCategories().Count;
        var rows = _fixture.Services.Reports.GetCategorySummary(null);

        Assert.Equal(expected, rows.Count);
        Assert.All(rows, r => Assert.False(string.IsNullOrEmpty(r.CategoryName)));
    }

    [Fact]
    public void 年の一覧が取得できる()
    {
        _fixture.CreateTask("年一覧",
            plannedStart: new DateTime(2026, 7, 1), plannedEnd: new DateTime(2026, 7, 31));

        var years = _fixture.Services.Reports.GetAvailableYears();

        Assert.Contains(2026, years);
    }

    [Fact]
    public void 月別レポートを組み立てられる()
    {
        var app = _fixture.CreateApp("月別レポート用");
        _fixture.CreateTask("1月のタスク", appId: app.AppId,
            plannedStart: new DateTime(2026, 1, 10), plannedEnd: new DateTime(2026, 1, 31),
            actualStart: new DateTime(2026, 1, 12), actualEnd: new DateTime(2026, 1, 30),
            statusCode: "RELEASED");

        var (months, categories, tasks) = _fixture.Services.BuildMonthlyReport(2026);

        Assert.Equal(12, months.Count);
        Assert.Equal(_fixture.Services.Categories.Count, categories.Count);
        Assert.Contains(tasks, t => t.Title == "1月のタスク");
        Assert.NotEmpty(tasks);
        Assert.True(months.First(m => m.Month == 1).CompletedCount >= 1);
    }

    [Fact]
    public void アプリのリリース月が集計される()
    {
        var app = _fixture.CreateApp("リリース月");
        var loaded = _fixture.Services.Apps.GetById(app.AppId)!;
        loaded.ReleasedOn = new DateTime(2026, 6, 15);
        loaded.LifecycleStatus = "PROD";
        _fixture.Services.Apps.Save(loaded, _fixture.Admin.UserId);

        var released = _fixture.Services.Reports.GetMonthlyReleasedAppCounts(2026);

        Assert.True(released.TryGetValue(6, out var count) && count >= 1);
    }
}

[Collection("database")]
public class AppLedgerDatabaseTests
{
    private readonly DatabaseFixture _fixture;

    public AppLedgerDatabaseTests(DatabaseFixture fixture) => _fixture = fixture;

    [Fact]
    public void アプリを登録して検索できる()
    {
        var app = _fixture.CreateApp("台帳テスト" + Guid.NewGuid().ToString("N")[..5]);

        var found = _fixture.Services.Apps.Search(app.AppName, null, null, null);

        Assert.Single(found);
        Assert.Equal(app.AppCode, found[0].AppCode);
    }

    [Fact]
    public void アプリコードは重複できない()
    {
        var app = _fixture.CreateApp();

        Assert.True(_fixture.Services.Apps.ExistsAppCode(app.AppCode));
        Assert.False(_fixture.Services.Apps.ExistsAppCode(app.AppCode, app.AppId));
    }

    [Fact]
    public void アプリコードが自動採番される()
    {
        var code = _fixture.Services.Apps.GenerateAppCode();

        Assert.StartsWith("APP-", code);
        Assert.False(_fixture.Services.Apps.ExistsAppCode(code));
    }

    [Fact]
    public void アプリのタスク件数と工数が集計される()
    {
        var app = _fixture.CreateApp("工数集計");
        _fixture.CreateTask("タスクA", appId: app.AppId, estimate: 12m, actual: 8m);
        _fixture.CreateTask("タスクB", appId: app.AppId, estimate: 8m, actual: 2m,
            statusCode: "RELEASED", actualEnd: _fixture.Today);

        var loaded = _fixture.Services.Apps.GetById(app.AppId)!;

        Assert.Equal(2, loaded.TaskCount);
        Assert.Equal(1, loaded.DoneTaskCount);
        Assert.Equal(20m, loaded.EstimateHours);
        Assert.Equal(10m, loaded.ActualHours);
    }

    [Fact]
    public void 無効化したアプリは既定の一覧に出ない()
    {
        var app = _fixture.CreateApp("無効化テスト");

        _fixture.Services.Apps.SetActive(app.AppId, false, _fixture.Admin.UserId);

        Assert.DoesNotContain(_fixture.Services.Apps.GetAll(), a => a.AppId == app.AppId);
        Assert.Contains(_fixture.Services.Apps.GetAll(includeInactive: true), a => a.AppId == app.AppId);
    }

    [Fact]
    public void 棚卸期限の超過を判定できる()
    {
        var app = _fixture.CreateApp("棚卸期限");
        var loaded = _fixture.Services.Apps.GetById(app.AppId)!;
        loaded.NextReviewOn = _fixture.Today.AddDays(-1);
        _fixture.Services.Apps.Save(loaded, _fixture.Admin.UserId);

        var reloaded = _fixture.Services.Apps.GetById(app.AppId)!;

        Assert.True(reloaded.IsReviewOverdue(_fixture.Today));
    }

    [Fact]
    public void 稼働状態別の件数が取得できる()
    {
        _fixture.CreateApp("稼働状態集計");

        var counts = _fixture.Services.Apps.GetLifecycleCounts();

        Assert.Contains(counts, c => c.LifecycleStatus == "DEV" && c.Count > 0);
    }
}

[Collection("database")]
public class MasterDatabaseTests
{
    private readonly DatabaseFixture _fixture;

    public MasterDatabaseTests(DatabaseFixture fixture) => _fixture = fixture;

    [Fact]
    public void カテゴリを追加できる()
    {
        var category = new Category
        {
            CategoryCode = "TEST" + Guid.NewGuid().ToString("N")[..6].ToUpperInvariant(),
            CategoryName = "テスト用カテゴリ",
            PurposeNote = "テストで作成した分類",
            ColorHex = "#123456",
            DisplayOrder = 900,
            IsActive = true,
        };

        var id = _fixture.Services.Masters.SaveCategory(category);
        var loaded = _fixture.Services.Masters.GetCategory(id);

        Assert.NotNull(loaded);
        Assert.Equal("テスト用カテゴリ", loaded!.CategoryName);
        Assert.Equal("#123456", loaded.ColorHex);
    }

    [Fact]
    public void カテゴリの使用件数が数えられる()
    {
        var categoryId = _fixture.Services.Categories.First().CategoryId;
        _fixture.CreateTask("使用件数テスト", categoryId: categoryId);

        Assert.True(_fixture.Services.Masters.CountCategoryUsage(categoryId) > 0);
    }

    [Fact]
    public void 利用者を追加すると初期パスワードでログインできる()
    {
        var loginId = "test" + Guid.NewGuid().ToString("N")[..6];
        var user = new UserAccount
        {
            LoginId = loginId,
            UserName = "テスト 利用者",
            DepartmentId = _fixture.Services.Departments.First().DepartmentId,
            RoleCode = "DEV",
            IsActive = true,
        };

        var id = _fixture.Services.Masters.SaveUser(user);
        var salt = AuthService.CreateSalt(loginId);
        _fixture.Services.Masters.UpdatePassword(id, AuthService.ComputeHash(salt, "Passw0rd!"), salt);

        var result = _fixture.Services.Auth.Authenticate(loginId, "Passw0rd!");

        Assert.True(result.Success);
    }

    [Fact]
    public void 無効な利用者はログインできない()
    {
        var loginId = "inactive" + Guid.NewGuid().ToString("N")[..6];
        var user = new UserAccount
        {
            LoginId = loginId,
            UserName = "無効 利用者",
            RoleCode = "DEV",
            IsActive = false,
        };
        var id = _fixture.Services.Masters.SaveUser(user);
        var salt = AuthService.CreateSalt(loginId);
        _fixture.Services.Masters.UpdatePassword(id, AuthService.ComputeHash(salt, "Passw0rd!"), salt);

        var result = _fixture.Services.Auth.Authenticate(loginId, "Passw0rd!");

        Assert.False(result.Success);
        Assert.Contains("無効化", result.Message);
    }

    [Fact]
    public void 状態マスタは5区分に分類される()
    {
        var statuses = _fixture.Services.Masters.GetStatuses();

        Assert.Contains(statuses, s => s.Kind == StatusKind.NotStarted);
        Assert.Contains(statuses, s => s.Kind == StatusKind.InProgress);
        Assert.Contains(statuses, s => s.Kind == StatusKind.Done);
        Assert.Contains(statuses, s => s.Kind == StatusKind.Suspended);
        Assert.Contains(statuses, s => s.Kind == StatusKind.Canceled);
    }
}
