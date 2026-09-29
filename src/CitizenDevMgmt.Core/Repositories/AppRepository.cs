using CitizenDevMgmt.Core.Data;
using CitizenDevMgmt.Core.Models;
using Microsoft.Data.SqlClient;

namespace CitizenDevMgmt.Core.Repositories;

/// <summary>市民開発アプリ台帳の読み書き。</summary>
public sealed class AppRepository
{
    private readonly SqlDatabase _db;

    public AppRepository(SqlDatabase db) => _db = db;

    private const string AppSelect = @"
SELECT a.app_id, a.app_code, a.app_name, a.description, a.department_id, a.owner_user_id,
       a.developer_user_id, a.platform_id, a.category_id, a.lifecycle_status, a.risk_level,
       a.user_count, a.released_on, a.last_review_on, a.next_review_on, a.is_active,
       ISNULL(d.department_name, N'')  AS department_name,
       ISNULL(ou.user_name, N'')       AS owner_name,
       ISNULL(du.user_name, N'')       AS developer_name,
       ISNULL(p.platform_name, N'')    AS platform_name,
       ISNULL(c.category_name, N'')    AS category_name,
       (SELECT COUNT(*) FROM dbo.t_task t WHERE t.app_id = a.app_id AND t.is_deleted = 0) AS task_count,
       (SELECT COUNT(*) FROM dbo.t_task t INNER JOIN dbo.m_status s ON s.status_id = t.status_id
         WHERE t.app_id = a.app_id AND t.is_deleted = 0 AND s.status_kind = N'DONE')      AS done_task_count,
       (SELECT ISNULL(SUM(t.estimate_hours), 0) FROM dbo.t_task t WHERE t.app_id = a.app_id AND t.is_deleted = 0) AS estimate_hours,
       (SELECT ISNULL(SUM(t.actual_hours), 0)   FROM dbo.t_task t WHERE t.app_id = a.app_id AND t.is_deleted = 0) AS actual_hours
FROM dbo.t_app a
LEFT JOIN dbo.m_department d ON d.department_id = a.department_id
LEFT JOIN dbo.m_user ou      ON ou.user_id      = a.owner_user_id
LEFT JOIN dbo.m_user du      ON du.user_id      = a.developer_user_id
LEFT JOIN dbo.m_platform p   ON p.platform_id   = a.platform_id
LEFT JOIN dbo.m_category c   ON c.category_id   = a.category_id";

    public List<AppItem> GetAll(bool includeInactive = false)
        => _db.Query(AppSelect + @"
WHERE (@includeInactive = 1 OR a.is_active = 1)
ORDER BY a.app_code;", MapApp, new { includeInactive });

    public List<AppItem> Search(string? keyword, int? departmentId, int? categoryId, string? lifecycleStatus, bool includeInactive = false)
    {
        var sql = AppSelect + @"
WHERE (@includeInactive = 1 OR a.is_active = 1)
  AND (@keyword IS NULL OR a.app_name LIKE @keyword OR a.app_code LIKE @keyword OR a.description LIKE @keyword)
  AND (@departmentId IS NULL OR a.department_id = @departmentId)
  AND (@categoryId IS NULL OR a.category_id = @categoryId)
  AND (@lifecycleStatus IS NULL OR a.lifecycle_status = @lifecycleStatus)
ORDER BY a.app_code;";
        return _db.Query(sql, MapApp, new
        {
            includeInactive,
            keyword = string.IsNullOrWhiteSpace(keyword) ? null : "%" + keyword.Trim() + "%",
            departmentId,
            categoryId,
            lifecycleStatus = string.IsNullOrWhiteSpace(lifecycleStatus) ? null : lifecycleStatus,
        });
    }

    public AppItem? GetById(int appId)
        => _db.Query(AppSelect + " WHERE a.app_id = @appId;", MapApp, new { appId }).FirstOrDefault();

    public bool ExistsAppCode(string appCode, int excludeAppId = 0)
        => _db.ExecuteScalar<int>("SELECT COUNT(*) FROM dbo.t_app WHERE app_code = @appCode AND app_id <> @excludeAppId;",
            new { appCode, excludeAppId }) > 0;

    public string GenerateAppCode()
    {
        const string sql = @"
SELECT ISNULL(MAX(TRY_CONVERT(int, SUBSTRING(app_code, 5, 10))), 0)
FROM dbo.t_app
WHERE app_code LIKE N'APP-%' AND TRY_CONVERT(int, SUBSTRING(app_code, 5, 10)) IS NOT NULL;";
        var max = _db.ExecuteScalar<int>(sql);
        return $"APP-{max + 1:000}";
    }

    public int Save(AppItem app, int operatorUserId)
    {
        if (app.AppId == 0)
        {
            const string insertSql = @"
INSERT INTO dbo.t_app
    (app_code, app_name, description, department_id, owner_user_id, developer_user_id,
     platform_id, category_id, lifecycle_status, risk_level, user_count,
     released_on, last_review_on, next_review_on, is_active, created_by, updated_by)
OUTPUT INSERTED.app_id
VALUES
    (@AppCode, @AppName, @Description, @DepartmentId, @OwnerUserId, @DeveloperUserId,
     @PlatformId, @CategoryId, @LifecycleStatus, @RiskLevel, @UserCount,
     @ReleasedOn, @LastReviewOn, @NextReviewOn, @IsActive, @OperatorUserId, @OperatorUserId);";
            return _db.ExecuteScalar<int>(insertSql, BuildParameters(app, operatorUserId));
        }

        const string updateSql = @"
UPDATE dbo.t_app
SET app_code = @AppCode, app_name = @AppName, description = @Description,
    department_id = @DepartmentId, owner_user_id = @OwnerUserId, developer_user_id = @DeveloperUserId,
    platform_id = @PlatformId, category_id = @CategoryId, lifecycle_status = @LifecycleStatus,
    risk_level = @RiskLevel, user_count = @UserCount, released_on = @ReleasedOn,
    last_review_on = @LastReviewOn, next_review_on = @NextReviewOn, is_active = @IsActive,
    updated_at = SYSDATETIME(), updated_by = @OperatorUserId
WHERE app_id = @AppId;";
        _db.Execute(updateSql, BuildParameters(app, operatorUserId));
        return app.AppId;
    }

    public int CountTasks(int appId)
        => _db.ExecuteScalar<int>("SELECT COUNT(*) FROM dbo.t_task WHERE app_id = @appId AND is_deleted = 0;", new { appId });

    public void SetActive(int appId, bool isActive, int operatorUserId)
        => _db.Execute(@"
UPDATE dbo.t_app SET is_active = @isActive, updated_at = SYSDATETIME(), updated_by = @operatorUserId
WHERE app_id = @appId;", new { appId, isActive, operatorUserId });

    public List<LifecycleCountRow> GetLifecycleCounts()
        => _db.Query(@"
SELECT lifecycle_status, COUNT(*) AS cnt
FROM dbo.t_app WHERE is_active = 1
GROUP BY lifecycle_status;", r => new LifecycleCountRow
        {
            LifecycleStatus = r.GetStringOrEmpty("lifecycle_status"),
            Count = r.GetIntOrDefault("cnt"),
        });

    private static object BuildParameters(AppItem app, int operatorUserId) => new
    {
        app.AppId,
        app.AppCode,
        app.AppName,
        app.Description,
        app.DepartmentId,
        app.OwnerUserId,
        app.DeveloperUserId,
        app.PlatformId,
        app.CategoryId,
        app.LifecycleStatus,
        app.RiskLevel,
        app.UserCount,
        ReleasedOn = (object?)app.ReleasedOn?.Date,
        LastReviewOn = (object?)app.LastReviewOn?.Date,
        NextReviewOn = (object?)app.NextReviewOn?.Date,
        app.IsActive,
        OperatorUserId = operatorUserId,
    };

    private static AppItem MapApp(SqlDataReader r) => new()
    {
        AppId = r.GetInt("app_id"),
        AppCode = r.GetStringOrEmpty("app_code"),
        AppName = r.GetStringOrEmpty("app_name"),
        Description = r.GetNullableString("description"),
        DepartmentId = r.GetNullableInt("department_id"),
        DepartmentName = r.GetStringOrEmpty("department_name"),
        OwnerUserId = r.GetNullableInt("owner_user_id"),
        OwnerName = r.GetStringOrEmpty("owner_name"),
        DeveloperUserId = r.GetNullableInt("developer_user_id"),
        DeveloperName = r.GetStringOrEmpty("developer_name"),
        PlatformId = r.GetNullableInt("platform_id"),
        PlatformName = r.GetStringOrEmpty("platform_name"),
        CategoryId = r.GetNullableInt("category_id"),
        CategoryName = r.GetStringOrEmpty("category_name"),
        LifecycleStatus = r.GetStringOrEmpty("lifecycle_status"),
        RiskLevel = r.GetStringOrEmpty("risk_level"),
        UserCount = r.GetIntOrDefault("user_count"),
        ReleasedOn = r.GetNullableDateTime("released_on"),
        LastReviewOn = r.GetNullableDateTime("last_review_on"),
        NextReviewOn = r.GetNullableDateTime("next_review_on"),
        IsActive = r.GetBoolOrFalse("is_active"),
        TaskCount = r.GetIntOrDefault("task_count"),
        DoneTaskCount = r.GetIntOrDefault("done_task_count"),
        EstimateHours = r.GetDecimalOrZero("estimate_hours"),
        ActualHours = r.GetDecimalOrZero("actual_hours"),
    };
}
