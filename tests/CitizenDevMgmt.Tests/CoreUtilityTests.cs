using CitizenDevMgmt.Core.Data;
using CitizenDevMgmt.Core.Models;
using CitizenDevMgmt.Core.Services;

namespace CitizenDevMgmt.Tests;

public class CsvExporterTests
{
    [Fact]
    public void カンマや引用符を含む値はエスケープされる()
    {
        Assert.Equal("\"a,b\"", CsvExporter.Escape("a,b"));
        Assert.Equal("\"a\"\"b\"", CsvExporter.Escape("a\"b"));
        Assert.Equal("abc", CsvExporter.Escape("abc"));
        Assert.Equal(string.Empty, CsvExporter.Escape(null));
    }

    [Fact]
    public void 改行を含む値も1セルとして出力できる()
    {
        Assert.Equal("\"1行目\n2行目\"", CsvExporter.Escape("1行目\n2行目"));
    }

    [Fact]
    public void タスク一覧をCSVに変換できる()
    {
        var tasks = new[]
        {
            TestData.Task(1, code: "TSK-0001", title: "経費,精算の自動化",
                plannedStart: new DateTime(2026, 9, 1), plannedEnd: new DateTime(2026, 9, 30)),
        };

        var csv = CsvExporter.BuildCsv(tasks, CsvExporter.TaskColumns);
        var lines = csv.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);

        Assert.StartsWith("タスクコード,件名,", lines[0]);
        Assert.Contains("\"経費,精算の自動化\"", lines[1]);
        Assert.Contains("2026/09/01", lines[1]);
        Assert.Equal(2, lines.Length);
    }

    [Fact]
    public void 月別集計をCSVに変換できる()
    {
        var rows = new[]
        {
            new MonthlyStatusRow { Year = 2026, Month = 4, CreatedCount = 3, CompletedCount = 2, PlannedHours = 12.5m },
        };

        var csv = CsvExporter.BuildCsv(rows, CsvExporter.MonthlyColumns);

        Assert.Contains("2026年4月", csv);
        Assert.Contains("12.5", csv);
    }

    [Fact]
    public void CSVはUTF8のBOM付きで保存される()
    {
        var path = Path.Combine(Path.GetTempPath(), $"citizendev_test_{Guid.NewGuid():N}.csv");
        try
        {
            CsvExporter.WriteFile(path, "テスト,値\n");
            var bytes = File.ReadAllBytes(path);

            Assert.Equal(0xEF, bytes[0]);
            Assert.Equal(0xBB, bytes[1]);
            Assert.Equal(0xBF, bytes[2]);
        }
        finally
        {
            File.Delete(path);
        }
    }
}

public class AuthHashTests
{
    [Fact]
    public void ソルトとパスワードからハッシュが決まる()
    {
        var hash1 = AuthService.ComputeHash("S_yamada", "Passw0rd!");
        var hash2 = AuthService.ComputeHash("S_yamada", "Passw0rd!");

        Assert.Equal(hash1, hash2);
        Assert.Equal(64, hash1.Length);
    }

    [Fact]
    public void ソルトが違えばハッシュも変わる()
    {
        Assert.NotEqual(
            AuthService.ComputeHash("S_yamada", "Passw0rd!"),
            AuthService.ComputeHash("S_sato", "Passw0rd!"));
    }

    [Fact]
    public void ログインIDからソルトを作る()
    {
        Assert.Equal("S_yamada", AuthService.CreateSalt("yamada"));
    }
}

public class EnumMapTests
{
    [Theory]
    [InlineData("NOT_STARTED", StatusKind.NotStarted)]
    [InlineData("IN_PROGRESS", StatusKind.InProgress)]
    [InlineData("DONE", StatusKind.Done)]
    [InlineData("SUSPENDED", StatusKind.Suspended)]
    [InlineData("CANCELED", StatusKind.Canceled)]
    [InlineData("UNKNOWN", StatusKind.NotStarted)]
    public void 状態区分を変換する(string code, StatusKind expected)
    {
        Assert.Equal(expected, EnumMap.ToStatusKind(code));
    }

    [Theory]
    [InlineData("ADMIN", UserRole.Admin)]
    [InlineData("PM", UserRole.Pm)]
    [InlineData("DEV", UserRole.Developer)]
    [InlineData("REVIEWER", UserRole.Reviewer)]
    [InlineData("VIEWER", UserRole.Viewer)]
    public void 役割を変換する(string code, UserRole expected)
    {
        Assert.Equal(expected, EnumMap.ToUserRole(code));
    }

    [Fact]
    public void 閲覧のみの利用者は編集できない()
    {
        var viewer = new UserAccount { RoleCode = "VIEWER" };
        var developer = new UserAccount { RoleCode = "DEV" };
        var pm = new UserAccount { RoleCode = "PM" };

        Assert.False(viewer.CanEdit);
        Assert.True(developer.CanEdit);
        Assert.False(developer.CanManageMaster);
        Assert.True(pm.CanManageMaster);
    }

    [Theory]
    [InlineData("PROD", "本番稼働")]
    [InlineData("PLAN", "企画")]
    [InlineData("RETIRED", "廃止")]
    public void アプリの稼働状態を日本語にする(string code, string expected)
    {
        Assert.Equal(expected, EnumMap.ToLifecycleName(code));
    }

    [Fact]
    public void タスクの表示用プロパティが期待どおり()
    {
        var parent = TestData.Task(1, parentTaskId: null, title: "親タスク");
        var child = TestData.Task(2, parentTaskId: 1, title: "子タスク", delayDays: 3);

        Assert.True(parent.IsParent);
        Assert.False(child.IsParent);
        Assert.Equal("親タスク", parent.DisplayTitle);
        Assert.StartsWith("　└ ", child.DisplayTitle);
        Assert.True(child.IsDelayed);
    }

    [Fact]
    public void 工数比率は予定工数が0なら0になる()
    {
        Assert.Equal(0m, TestData.Task(1, estimate: 0m, actual: 5m).HoursRatio);
        Assert.Equal(50m, TestData.Task(1, estimate: 10m, actual: 5m).HoursRatio);
    }
}

public class AppConfigTests
{
    [Fact]
    public void 設定ファイルが無ければ既定値を返す()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"citizendev_cfg_{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var config = AppConfig.Load(directory);

            Assert.Equal(AppConfig.DefaultConnectionString, config.ConnectionString);
            Assert.Equal("既定値", config.SourceDescription);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void 設定ファイルから接続文字列と組織名を読む()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"citizendev_cfg_{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            File.WriteAllText(Path.Combine(directory, "appsettings.json"), """
{
  "ConnectionStrings": { "CitizenDevMgmt": "Server=(local);Database=X;Trusted_Connection=True;" },
  "Application": { "OrganizationName": "検証用組織", "ChatRefreshSeconds": 15 }
}
""");

            var config = AppConfig.Load(directory);

            Assert.Contains("Database=X", config.ConnectionString);
            Assert.Equal("検証用組織", config.OrganizationName);
            Assert.Equal(15, config.ChatRefreshSeconds);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void 壊れた設定ファイルは例外になる()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"citizendev_cfg_{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            File.WriteAllText(Path.Combine(directory, "appsettings.json"), "{ これはJSONではない");

            Assert.Throws<InvalidOperationException>(() => AppConfig.Load(directory));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }
}

public class HistoryDiffTests
{
    [Fact]
    public void 変更された項目だけ履歴になる()
    {
        var original = TestData.Task(1, title: "旧タイトル", progress: 30,
            plannedStart: new DateTime(2026, 9, 1), plannedEnd: new DateTime(2026, 9, 30));
        var updated = original.Clone();
        updated.Title = "新タイトル";
        updated.ProgressRate = 60;

        var entries = TaskService.BuildHistoryEntries(original, updated, userId: 2);

        Assert.Equal(2, entries.Count);
        Assert.Contains(entries, e => e.FieldName == "title" && e.OldValue == "旧タイトル" && e.NewValue == "新タイトル");
        Assert.Contains(entries, e => e.FieldName == "progress_rate" && e.NewValue == "60");
        Assert.All(entries, e => Assert.Equal(2, e.ChangedBy));
    }

    [Fact]
    public void 変更がなければ履歴は作られない()
    {
        var original = TestData.Task(1);
        var updated = original.Clone();

        Assert.Empty(TaskService.BuildHistoryEntries(original, updated, userId: 1));
    }

    [Fact]
    public void 日付の変更はyyyyMMdd形式で記録される()
    {
        var original = TestData.Task(1, plannedEnd: new DateTime(2026, 9, 30));
        var updated = original.Clone();
        updated.PlannedEndDate = new DateTime(2026, 10, 15);

        var entries = TaskService.BuildHistoryEntries(original, updated, 1);

        var entry = Assert.Single(entries);
        Assert.Equal("planned_end_date", entry.FieldName);
        Assert.Equal("2026/09/30", entry.OldValue);
        Assert.Equal("2026/10/15", entry.NewValue);
    }

    [Fact]
    public void 担当者の変更は氏名で記録される()
    {
        var original = TestData.Task(1);
        original.AssigneeUserId = 4;
        original.AssigneeName = "鈴木 大輔";
        var updated = original.Clone();
        updated.AssigneeUserId = 5;
        updated.AssigneeName = "高橋 由紀";

        var entry = Assert.Single(TaskService.BuildHistoryEntries(original, updated, 1));

        Assert.Equal("assignee_user_id", entry.FieldName);
        Assert.Equal("鈴木 大輔", entry.OldValue);
        Assert.Equal("高橋 由紀", entry.NewValue);
    }
}
