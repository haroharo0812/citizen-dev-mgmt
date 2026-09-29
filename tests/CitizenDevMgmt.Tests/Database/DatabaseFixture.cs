using System.Text.RegularExpressions;
using CitizenDevMgmt.Core.Data;
using CitizenDevMgmt.Core.Models;
using CitizenDevMgmt.Core.Services;
using Microsoft.Data.SqlClient;

namespace CitizenDevMgmt.Tests.Database;

/// <summary>
/// 実際の SQL Server 上にテスト専用データベースを作成して共有するフィクスチャ。
/// db フォルダの 01_schema.sql / 02_seed_master.sql をそのまま実行するため、
/// 本番相当のスキーマに対してリポジトリを検証できる。
/// </summary>
public sealed class DatabaseFixture : IDisposable
{
    public const string TestDatabaseName = "CitizenDevMgmtDb_Test";

    public DatabaseFixture()
    {
        ScriptDirectory = SqlScriptRunner.FindScriptDirectory();

        SqlScriptRunner.Run(Path.Combine(ScriptDirectory, "01_schema.sql"), TestDatabaseName);
        SqlScriptRunner.Run(Path.Combine(ScriptDirectory, "02_seed_master.sql"), TestDatabaseName);

        ConnectionString =
            $@"Server=.\SQLEXPRESS;Database={TestDatabaseName};Trusted_Connection=True;TrustServerCertificate=True;Encrypt=False;";

        Services = new AppServices(new AppConfig { ConnectionString = ConnectionString })
        {
            TodayProvider = () => Today,
        };

        Admin = Services.Masters.GetUserByLogin("admin")!;
        Developer = Services.Masters.GetUserByLogin("suzuki")!;
        Reviewer = Services.Masters.GetUserByLogin("yamamoto")!;
        Viewer = Services.Masters.GetUserByLogin("kimura")!;
        Services.CurrentUser = Admin;
    }

    /// <summary>テストで基準日として扱う日付。</summary>
    public DateTime Today { get; } = new(2026, 9, 21);

    public string ScriptDirectory { get; }

    public string ConnectionString { get; } = string.Empty;

    public AppServices Services { get; } = null!;

    public UserAccount Admin { get; } = null!;

    public UserAccount Developer { get; } = null!;

    public UserAccount Reviewer { get; } = null!;

    public UserAccount Viewer { get; } = null!;

    /// <summary>テスト用のアプリを作る。</summary>
    public AppItem CreateApp(string? name = null)
    {
        var app = new AppItem
        {
            AppCode = "T" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant(),
            AppName = name ?? "テスト用アプリ",
            DepartmentId = Services.Departments.First().DepartmentId,
            OwnerUserId = Admin.UserId,
            DeveloperUserId = Developer.UserId,
            PlatformId = Services.Platforms.First().PlatformId,
            CategoryId = Services.Categories.First().CategoryId,
            LifecycleStatus = "DEV",
            RiskLevel = "LOW",
            IsActive = true,
        };
        app.AppId = Services.Apps.Save(app, Admin.UserId);
        return Services.Apps.GetById(app.AppId)!;
    }

    /// <summary>テスト用のタスクを作って保存する。</summary>
    public TaskItem CreateTask(
        string? title = null,
        int? appId = null,
        int? parentTaskId = null,
        string statusCode = "DEV",
        int? categoryId = null,
        DateTime? plannedStart = null,
        DateTime? plannedEnd = null,
        DateTime? actualStart = null,
        DateTime? actualEnd = null,
        int progress = 40,
        decimal estimate = 10m,
        decimal actual = 4m,
        int? assigneeUserId = null,
        UserAccount? user = null)
    {
        var status = Services.Statuses.First(s => s.StatusCode == statusCode);
        var task = new TaskItem
        {
            TaskCode = "T" + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant(),
            Title = title ?? "テストタスク",
            AppId = appId,
            ParentTaskId = parentTaskId,
            CategoryId = categoryId ?? Services.Categories.First().CategoryId,
            StatusId = status.StatusId,
            Priority = 2,
            AssigneeUserId = assigneeUserId ?? Developer.UserId,
            RequesterUserId = Admin.UserId,
            PlannedStartDate = plannedStart ?? Today.AddDays(-10),
            PlannedEndDate = plannedEnd ?? Today.AddDays(10),
            ActualStartDate = actualStart ?? Today.AddDays(-9),
            ActualEndDate = actualEnd,
            ProgressRate = progress,
            EstimateHours = estimate,
            ActualHours = actual,
        };

        var result = Services.Tasks.Save(task, user ?? Admin, Today);
        Assert.True(result.Success, result.Message);
        return Services.Tasks.GetById(result.TaskId, Admin.UserId)!;
    }

    public void Dispose()
    {
        // テスト結果を確認できるようにデータベースは残す（再実行時に作り直される）。
    }
}

[CollectionDefinition("database")]
public sealed class DatabaseCollection : ICollectionFixture<DatabaseFixture>
{
}

/// <summary>sqlcmd 用スクリプトを ADO.NET から実行するヘルパー。</summary>
internal static class SqlScriptRunner
{
    private const string MasterConnectionString =
        @"Server=.\SQLEXPRESS;Database=master;Trusted_Connection=True;TrustServerCertificate=True;Encrypt=False;";

    /// <summary>リポジトリ内の db フォルダを探す。</summary>
    public static string FindScriptDirectory()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, "db", "01_schema.sql");
            if (File.Exists(candidate))
            {
                return Path.Combine(directory.FullName, "db");
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("db フォルダ（01_schema.sql）が見つかりませんでした。");
    }

    /// <summary>
    /// :setvar 行を除去し、$(DbName) を対象DB名へ置換したうえで GO ごとに分割して実行する。
    /// </summary>
    public static void Run(string path, string databaseName)
    {
        var text = File.ReadAllText(path).TrimStart('\uFEFF');
        text = Regex.Replace(text, @"^\s*:setvar[^\r\n]*\r?\n", string.Empty, RegexOptions.Multiline);
        text = text.Replace("$(DbName)", databaseName);

        var batches = Regex.Split(text, @"^\s*GO\s*$", RegexOptions.Multiline)
            .Select(b => b.Trim())
            .Where(b => b.Length > 0)
            .ToList();

        using var connection = new SqlConnection(MasterConnectionString);
        connection.Open();

        foreach (var batch in batches)
        {
            using var command = new SqlCommand(batch, connection) { CommandTimeout = 120 };
            command.ExecuteNonQuery();
        }
    }
}
