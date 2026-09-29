using CitizenDevMgmt.Core.Data;
using CitizenDevMgmt.Core.Models;
using CitizenDevMgmt.Core.Repositories;

namespace CitizenDevMgmt.Core.Services;

/// <summary>
/// 画面から利用するサービス一式の組み立て（簡易DIコンテナ）。
/// アプリケーション起動時に1つ生成し、各画面へ渡す。
/// </summary>
public sealed class AppServices
{
    public AppServices(AppConfig config)
    {
        Config = config;
        Database = new SqlDatabase(config.ConnectionString);

        Masters = new MasterRepository(Database);
        Apps = new AppRepository(Database);
        TasksRepository = new TaskRepository(Database);
        CommentsRepository = new CommentRepository(Database);
        Histories = new HistoryRepository(Database);
        Reports = new ReportRepository(Database);

        Auth = new AuthService(Masters);
        Tasks = new TaskService(TasksRepository, Histories, CommentsRepository, Masters);
        Comments = new CommentService(CommentsRepository);
    }

    public AppConfig Config { get; }
    public SqlDatabase Database { get; }

    public MasterRepository Masters { get; }
    public AppRepository Apps { get; }
    public TaskRepository TasksRepository { get; }
    public CommentRepository CommentsRepository { get; }
    public HistoryRepository Histories { get; }
    public ReportRepository Reports { get; }

    public AuthService Auth { get; }
    public TaskService Tasks { get; }
    public CommentService Comments { get; }

    /// <summary>ログイン中の利用者。ログイン前は null。</summary>
    public UserAccount? CurrentUser { get; set; }

    public UserAccount RequireUser() => CurrentUser
        ?? throw new InvalidOperationException("ログインしていません。");

    public int CurrentUserId => CurrentUser?.UserId ?? 0;

    /// <summary>基準日。テストから差し替えられるようにしている。</summary>
    public Func<DateTime> TodayProvider { get; set; } = () => DateTime.Today;

    public DateTime Today => TodayProvider().Date;

    // ------------------------------------------------------------------ 参照系のキャッシュ
    private List<Category>? _categoryCache;
    private List<TaskStatusDef>? _statusCache;
    private List<UserAccount>? _userCache;
    private List<Department>? _departmentCache;
    private List<PlatformItem>? _platformCache;

    public List<Category> Categories => _categoryCache ??= Masters.GetCategories();
    public List<TaskStatusDef> Statuses => _statusCache ??= Masters.GetStatuses();
    public List<UserAccount> Users => _userCache ??= Masters.GetUsers();
    public List<Department> Departments => _departmentCache ??= Masters.GetDepartments();
    public List<PlatformItem> Platforms => _platformCache ??= Masters.GetPlatforms();

    /// <summary>マスタを変更したときに呼び、キャッシュを破棄する。</summary>
    public void ClearMasterCache()
    {
        _categoryCache = null;
        _statusCache = null;
        _userCache = null;
        _departmentCache = null;
        _platformCache = null;
    }

    public Category? FindCategory(int categoryId) => Categories.FirstOrDefault(c => c.CategoryId == categoryId);

    public TaskStatusDef? FindStatus(int statusId) => Statuses.FirstOrDefault(s => s.StatusId == statusId);

    public StatusKind KindOf(int statusId) => FindStatus(statusId)?.Kind ?? StatusKind.NotStarted;

    public UserAccount? FindUser(int? userId) => userId.HasValue ? Users.FirstOrDefault(u => u.UserId == userId.Value) : null;

    /// <summary>月別開発状況（要件③）を組み立てる。</summary>
    public (List<MonthlyStatusRow> Months, List<CategorySummaryRow> Categories, List<TaskItem> Tasks) BuildMonthlyReport(int year)
    {
        var tasks = TasksRepository.GetTasksForYear(year, CurrentUserId);
        var released = Reports.GetMonthlyReleasedAppCounts(year);
        var months = MonthlyReportBuilder.Build(tasks, year, released, Today);
        var categories = MonthlyReportBuilder.BuildCategoryMatrix(tasks, year, Categories);
        return (months, categories, tasks);
    }
}
