using CitizenDevMgmt.Core.Data;
using CitizenDevMgmt.Core.Models;

namespace CitizenDevMgmt.Core.Repositories;

/// <summary>ダッシュボード・月別集計のための集計クエリ。</summary>
public sealed class ReportRepository
{
    private readonly SqlDatabase _db;

    public ReportRepository(SqlDatabase db) => _db = db;

    /// <summary>ダッシュボードの概況値をまとめて取得する。</summary>
    public DashboardSummary GetDashboardSummary(int currentUserId, DateTime today)
    {
        const string sql = @"
DECLARE @today date = @todayValue;
DECLARE @monthStart date = DATEFROMPARTS(YEAR(@today), MONTH(@today), 1);
DECLARE @nextMonth  date = DATEADD(month, 1, @monthStart);

SELECT
    (SELECT COUNT(*) FROM dbo.v_task_list) AS total_count,
    (SELECT COUNT(*) FROM dbo.v_task_list WHERE status_kind = N'NOT_STARTED') AS not_started_count,
    (SELECT COUNT(*) FROM dbo.v_task_list WHERE status_kind = N'IN_PROGRESS') AS in_progress_count,
    (SELECT COUNT(*) FROM dbo.v_task_list WHERE status_kind = N'DONE')        AS done_count,
    (SELECT COUNT(*) FROM dbo.v_task_list WHERE status_kind = N'SUSPENDED')   AS suspended_count,
    (SELECT COUNT(*) FROM dbo.v_task_list WHERE status_kind = N'CANCELED')    AS canceled_count,
    (SELECT COUNT(*) FROM dbo.v_task_list WHERE delay_days > 0)               AS delayed_count,
    (SELECT COUNT(*) FROM dbo.v_task_list
      WHERE status_kind NOT IN (N'DONE', N'CANCELED')
        AND planned_end_date BETWEEN @today AND DATEADD(day, 7, @today))      AS due7_count,
    (SELECT COUNT(*) FROM dbo.v_task_list
      WHERE actual_end_date >= @monthStart AND actual_end_date < @nextMonth)  AS completed_this_month,
    (SELECT COUNT(*) FROM dbo.v_task_list
      WHERE created_at >= @monthStart AND created_at < @nextMonth)            AS created_this_month,
    (SELECT COUNT(*) FROM dbo.v_task_list
      WHERE assignee_user_id = @currentUserId
        AND status_kind NOT IN (N'DONE', N'CANCELED'))                        AS my_task_count,
    (SELECT COUNT(*) FROM dbo.t_task_comment c
       INNER JOIN dbo.t_task t ON t.task_id = c.task_id AND t.is_deleted = 0
       LEFT JOIN dbo.t_task_comment_read rd ON rd.task_id = c.task_id AND rd.user_id = @currentUserId
      WHERE c.is_deleted = 0 AND c.user_id <> @currentUserId
        AND (rd.last_read_comment_id IS NULL OR c.comment_id > rd.last_read_comment_id)) AS my_unread_count,
    (SELECT COUNT(*) FROM dbo.t_app WHERE is_active = 1)                       AS app_total,
    (SELECT COUNT(*) FROM dbo.t_app WHERE is_active = 1 AND lifecycle_status = N'PROD') AS app_prod,
    (SELECT COUNT(*) FROM dbo.t_app WHERE is_active = 1 AND risk_level = N'HIGH')       AS app_high_risk,
    (SELECT COUNT(*) FROM dbo.t_app WHERE is_active = 1 AND next_review_on < @today)    AS app_review_overdue,
    (SELECT ISNULL(SUM(v.estimate_hours), 0) FROM dbo.v_task_list v
      WHERE NOT EXISTS (SELECT 1 FROM dbo.t_task ct WHERE ct.parent_task_id = v.task_id AND ct.is_deleted = 0)) AS total_estimate,
    (SELECT ISNULL(SUM(v.actual_hours), 0)   FROM dbo.v_task_list v
      WHERE NOT EXISTS (SELECT 1 FROM dbo.t_task ct WHERE ct.parent_task_id = v.task_id AND ct.is_deleted = 0)) AS total_actual;";

        var rows = _db.Query(sql, r => new DashboardSummary
        {
            TotalTaskCount = r.GetIntOrDefault("total_count"),
            NotStartedCount = r.GetIntOrDefault("not_started_count"),
            InProgressCount = r.GetIntOrDefault("in_progress_count"),
            DoneCount = r.GetIntOrDefault("done_count"),
            SuspendedCount = r.GetIntOrDefault("suspended_count"),
            CanceledCount = r.GetIntOrDefault("canceled_count"),
            DelayedCount = r.GetIntOrDefault("delayed_count"),
            DueWithin7DaysCount = r.GetIntOrDefault("due7_count"),
            CompletedThisMonthCount = r.GetIntOrDefault("completed_this_month"),
            CreatedThisMonthCount = r.GetIntOrDefault("created_this_month"),
            MyTaskCount = r.GetIntOrDefault("my_task_count"),
            MyUnreadCommentCount = r.GetIntOrDefault("my_unread_count"),
            AppTotalCount = r.GetIntOrDefault("app_total"),
            AppInProductionCount = r.GetIntOrDefault("app_prod"),
            AppHighRiskCount = r.GetIntOrDefault("app_high_risk"),
            AppReviewOverdueCount = r.GetIntOrDefault("app_review_overdue"),
            TotalEstimateHours = r.GetDecimalOrZero("total_estimate"),
            TotalActualHours = r.GetDecimalOrZero("total_actual"),
        }, new { currentUserId, todayValue = today.Date });

        return rows.Count > 0 ? rows[0] : new DashboardSummary();
    }

    /// <summary>カテゴリ別の件数・工数（全期間、または年指定）。</summary>
    public List<CategorySummaryRow> GetCategorySummary(int? year)
    {
        const string sql = @"
SELECT c.category_id, c.category_name, c.color_hex,
       COUNT(v.task_id) AS total_count,
       SUM(CASE WHEN v.status_kind = N'DONE' THEN 1 ELSE 0 END)        AS done_count,
       SUM(CASE WHEN v.status_kind = N'IN_PROGRESS' THEN 1 ELSE 0 END) AS in_progress_count,
       SUM(CASE WHEN v.status_kind = N'NOT_STARTED' THEN 1 ELSE 0 END) AS not_started_count,
       SUM(CASE WHEN v.delay_days > 0 THEN 1 ELSE 0 END)               AS delayed_count,
       ISNULL(SUM(v.estimate_hours), 0)                                AS estimate_hours,
       ISNULL(SUM(v.actual_hours), 0)                                  AS actual_hours
FROM dbo.m_category c
LEFT JOIN dbo.v_task_list v
       ON v.category_id = c.category_id
      /* 子タスクを持つサマリ行は二重計上になるため除外する */
      AND NOT EXISTS (SELECT 1 FROM dbo.t_task ct WHERE ct.parent_task_id = v.task_id AND ct.is_deleted = 0)
      AND (@year IS NULL OR YEAR(ISNULL(v.planned_start_date, v.created_at)) = @year)
WHERE c.is_active = 1
GROUP BY c.category_id, c.category_name, c.color_hex, c.display_order
ORDER BY c.display_order;";

        return _db.Query(sql, r => new CategorySummaryRow
        {
            CategoryId = r.GetInt("category_id"),
            CategoryName = r.GetStringOrEmpty("category_name"),
            ColorHex = r.GetStringOrEmpty("color_hex"),
            TotalCount = r.GetIntOrDefault("total_count"),
            DoneCount = r.GetIntOrDefault("done_count"),
            InProgressCount = r.GetIntOrDefault("in_progress_count"),
            NotStartedCount = r.GetIntOrDefault("not_started_count"),
            DelayedCount = r.GetIntOrDefault("delayed_count"),
            EstimateHours = r.GetDecimalOrZero("estimate_hours"),
            ActualHours = r.GetDecimalOrZero("actual_hours"),
        }, new { year });
    }

    /// <summary>月別のアプリ本番リリース件数（リリース日ベース）。</summary>
    public Dictionary<int, int> GetMonthlyReleasedAppCounts(int year)
        => _db.Query(@"
SELECT MONTH(released_on) AS m, COUNT(*) AS cnt
FROM dbo.t_app
WHERE released_on IS NOT NULL AND YEAR(released_on) = @year
GROUP BY MONTH(released_on);", r => (Month: r.GetIntOrDefault("m"), Count: r.GetIntOrDefault("cnt")), new { year })
            .ToDictionary(x => x.Month, x => x.Count);

    /// <summary>タスクを持つ年の一覧（月別画面の年コンボ用）。</summary>
    public List<int> GetAvailableYears()
    {
        var years = _db.Query(@"
SELECT DISTINCT y FROM (
    SELECT YEAR(planned_start_date) AS y FROM dbo.v_task_list WHERE planned_start_date IS NOT NULL
    UNION
    SELECT YEAR(planned_end_date)   FROM dbo.v_task_list WHERE planned_end_date IS NOT NULL
    UNION
    SELECT YEAR(created_at)         FROM dbo.v_task_list
) x
WHERE y IS NOT NULL
ORDER BY y;", r => r.GetIntOrDefault("y"));

        if (years.Count == 0)
        {
            years.Add(DateTime.Today.Year);
        }

        return years;
    }
}
