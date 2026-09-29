using System.Text;
using CitizenDevMgmt.Core.Data;
using CitizenDevMgmt.Core.Models;
using Microsoft.Data.SqlClient;

namespace CitizenDevMgmt.Core.Repositories;

/// <summary>更新が競合したときに送出する例外。</summary>
public sealed class ConcurrencyConflictException : Exception
{
    public ConcurrencyConflictException(string message) : base(message) { }
}

/// <summary>タスクおよび依存関係の読み書き。</summary>
public sealed class TaskRepository
{
    private readonly SqlDatabase _db;

    public TaskRepository(SqlDatabase db) => _db = db;

    private const string TaskSelect = @"
SELECT v.*,
       (SELECT COUNT(*)
          FROM dbo.t_task_comment cm
          LEFT JOIN dbo.t_task_comment_read rd
                 ON rd.task_id = cm.task_id AND rd.user_id = @currentUserId
         WHERE cm.task_id = v.task_id
           AND cm.is_deleted = 0
           AND cm.user_id <> @currentUserId
           AND (rd.last_read_comment_id IS NULL OR cm.comment_id > rd.last_read_comment_id)) AS unread_count,
       t.row_version
FROM dbo.v_task_list v
INNER JOIN dbo.t_task t ON t.task_id = v.task_id";

    /// <summary>条件に一致するタスクを取得する。</summary>
    public List<TaskItem> Search(TaskSearchCondition condition, int currentUserId)
    {
        var where = new StringBuilder(" WHERE 1 = 1");
        var parameters = new List<SqlParameter> { new("@currentUserId", currentUserId) };

        void Add(string clause, string name, object value)
        {
            where.Append(clause);
            parameters.Add(new SqlParameter(name, value));
        }

        if (!string.IsNullOrWhiteSpace(condition.Keyword))
        {
            where.Append(" AND (v.title LIKE @keyword OR v.task_code LIKE @keyword OR v.description LIKE @keyword"
                       + " OR v.app_name LIKE @keyword OR v.assignee_name LIKE @keyword)");
            parameters.Add(new SqlParameter("@keyword", "%" + condition.Keyword.Trim() + "%"));
        }

        if (condition.CategoryId.HasValue) Add(" AND v.category_id = @categoryId", "@categoryId", condition.CategoryId.Value);
        if (condition.StatusId.HasValue) Add(" AND v.status_id = @statusId", "@statusId", condition.StatusId.Value);
        if (condition.StatusKind.HasValue) Add(" AND v.status_kind = @statusKind", "@statusKind", ToKindCode(condition.StatusKind.Value));
        if (condition.AssigneeUserId.HasValue) Add(" AND v.assignee_user_id = @assigneeId", "@assigneeId", condition.AssigneeUserId.Value);
        if (condition.AppId.HasValue) Add(" AND v.app_id = @appId", "@appId", condition.AppId.Value);
        if (condition.DepartmentId.HasValue) Add(" AND v.department_id = @departmentId", "@departmentId", condition.DepartmentId.Value);
        if (condition.Priority.HasValue) Add(" AND v.priority = @priority", "@priority", condition.Priority.Value);
        if (condition.PlannedFrom.HasValue) Add(" AND (v.planned_end_date IS NULL OR v.planned_end_date >= @plannedFrom)", "@plannedFrom", condition.PlannedFrom.Value.Date);
        if (condition.PlannedTo.HasValue) Add(" AND (v.planned_start_date IS NULL OR v.planned_start_date <= @plannedTo)", "@plannedTo", condition.PlannedTo.Value.Date);
        if (condition.ExcludeClosed) where.Append(" AND v.status_kind NOT IN (N'DONE', N'CANCELED')");
        if (condition.OnlyDelayed) where.Append(" AND v.delay_days > 0");
        if (condition.ExcludeParents) where.Append(" AND v.parent_task_id IS NOT NULL");

        var sql = TaskSelect + where + @"
ORDER BY ISNULL(v.app_code, N'ZZZ'),
         ISNULL(v.parent_task_id, v.task_id),
         CASE WHEN v.parent_task_id IS NULL THEN 0 ELSE 1 END,
         v.sort_order, v.task_id;";

        using var connection = _db.OpenConnection();
        using var command = new SqlCommand(sql, connection);
        foreach (var p in parameters)
        {
            command.Parameters.Add(p);
        }

        using var reader = command.ExecuteReader();
        var list = new List<TaskItem>();
        while (reader.Read())
        {
            list.Add(MapTask(reader));
        }

        return list;
    }

    public TaskItem? GetById(int taskId, int currentUserId)
        => _db.Query(TaskSelect + " WHERE v.task_id = @taskId;", MapTask, new { taskId, currentUserId }).FirstOrDefault();

    public TaskItem? GetByCode(string taskCode, int currentUserId)
        => _db.Query(TaskSelect + " WHERE v.task_code = @taskCode;", MapTask, new { taskCode, currentUserId }).FirstOrDefault();

    public List<TaskItem> GetChildren(int parentTaskId, int currentUserId)
        => _db.Query(TaskSelect + " WHERE v.parent_task_id = @parentTaskId ORDER BY v.sort_order, v.task_id;",
            MapTask, new { parentTaskId, currentUserId });

    /// <summary>親タスクの候補（自分自身と自分の子は除く）。</summary>
    public List<TaskItem> GetParentCandidates(int excludeTaskId, int currentUserId)
        => _db.Query(TaskSelect + @"
 WHERE v.parent_task_id IS NULL AND v.task_id <> @excludeTaskId
 ORDER BY ISNULL(v.app_code, N'ZZZ'), v.task_id;", MapTask, new { excludeTaskId, currentUserId });

    /// <summary>指定年に予定・実績が重なるタスク（月別集計用）。</summary>
    public List<TaskItem> GetTasksForYear(int year, int currentUserId)
    {
        var from = new DateTime(year, 1, 1);
        var to = new DateTime(year, 12, 31);
        const string sql = TaskSelect + @"
 WHERE (v.planned_start_date <= @to   AND ISNULL(v.planned_end_date, v.planned_start_date) >= @from)
    OR (v.actual_start_date  <= @to   AND ISNULL(v.actual_end_date,  @to)                  >= @from)
    OR (v.created_at >= @from AND v.created_at < DATEADD(day, 1, @to))
 ORDER BY v.task_id;";
        return _db.Query(sql, MapTask, new { from, to, currentUserId });
    }

    /// <summary>新しいタスクコードを採番する（TSK-0001 形式）。</summary>
    public string GenerateTaskCode()
    {
        const string sql = @"
SELECT ISNULL(MAX(TRY_CONVERT(int, SUBSTRING(task_code, 5, 10))), 0)
FROM dbo.t_task
WHERE task_code LIKE N'TSK-%' AND TRY_CONVERT(int, SUBSTRING(task_code, 5, 10)) IS NOT NULL;";
        var max = _db.ExecuteScalar<int>(sql);
        return $"TSK-{max + 1:0000}";
    }

    public bool ExistsTaskCode(string taskCode, int excludeTaskId = 0)
        => _db.ExecuteScalar<int>(
            "SELECT COUNT(*) FROM dbo.t_task WHERE task_code = @taskCode AND task_id <> @excludeTaskId;",
            new { taskCode, excludeTaskId }) > 0;

    public int Insert(TaskItem task, int operatorUserId)
    {
        const string sql = @"
INSERT INTO dbo.t_task
    (task_code, app_id, parent_task_id, category_id, status_id, priority, title, description,
     assignee_user_id, requester_user_id, planned_start_date, planned_end_date,
     actual_start_date, actual_end_date, progress_rate, estimate_hours, actual_hours,
     is_milestone, sort_order, created_by, updated_by)
OUTPUT INSERTED.task_id
VALUES
    (@TaskCode, @AppId, @ParentTaskId, @CategoryId, @StatusId, @Priority, @Title, @Description,
     @AssigneeUserId, @RequesterUserId, @PlannedStartDate, @PlannedEndDate,
     @ActualStartDate, @ActualEndDate, @ProgressRate, @EstimateHours, @ActualHours,
     @IsMilestone, @SortOrder, @OperatorUserId, @OperatorUserId);";

        return _db.ExecuteScalar<int>(sql, new
        {
            task.TaskCode,
            task.AppId,
            task.ParentTaskId,
            task.CategoryId,
            task.StatusId,
            Priority = (byte)task.Priority,
            task.Title,
            task.Description,
            task.AssigneeUserId,
            task.RequesterUserId,
            PlannedStartDate = (object?)task.PlannedStartDate?.Date,
            PlannedEndDate = (object?)task.PlannedEndDate?.Date,
            ActualStartDate = (object?)task.ActualStartDate?.Date,
            ActualEndDate = (object?)task.ActualEndDate?.Date,
            task.ProgressRate,
            task.EstimateHours,
            task.ActualHours,
            task.IsMilestone,
            task.SortOrder,
            OperatorUserId = operatorUserId,
        });
    }

    /// <summary>タスクを更新する。row_version が一致しない場合は ConcurrencyConflictException。</summary>
    public void Update(TaskItem task, int operatorUserId)
    {
        const string sql = @"
UPDATE dbo.t_task
SET task_code = @TaskCode, app_id = @AppId, parent_task_id = @ParentTaskId, category_id = @CategoryId,
    status_id = @StatusId, priority = @Priority, title = @Title, description = @Description,
    assignee_user_id = @AssigneeUserId, requester_user_id = @RequesterUserId,
    planned_start_date = @PlannedStartDate, planned_end_date = @PlannedEndDate,
    actual_start_date = @ActualStartDate, actual_end_date = @ActualEndDate,
    progress_rate = @ProgressRate, estimate_hours = @EstimateHours, actual_hours = @ActualHours,
    is_milestone = @IsMilestone, sort_order = @SortOrder,
    updated_at = SYSDATETIME(), updated_by = @OperatorUserId
WHERE task_id = @TaskId
  AND (@RowVersion IS NULL OR row_version = @RowVersion);";

        var affected = _db.Execute(sql, new
        {
            task.TaskId,
            task.TaskCode,
            task.AppId,
            task.ParentTaskId,
            task.CategoryId,
            task.StatusId,
            Priority = (byte)task.Priority,
            task.Title,
            task.Description,
            task.AssigneeUserId,
            task.RequesterUserId,
            PlannedStartDate = (object?)task.PlannedStartDate?.Date,
            PlannedEndDate = (object?)task.PlannedEndDate?.Date,
            ActualStartDate = (object?)task.ActualStartDate?.Date,
            ActualEndDate = (object?)task.ActualEndDate?.Date,
            task.ProgressRate,
            task.EstimateHours,
            task.ActualHours,
            task.IsMilestone,
            task.SortOrder,
            RowVersion = (object?)task.RowVersion,
            OperatorUserId = operatorUserId,
        });

        if (affected == 0)
        {
            throw new ConcurrencyConflictException(
                "他の利用者が先にこのタスクを更新したため、保存できませんでした。画面を再読み込みしてからやり直してください。");
        }
    }

    /// <summary>論理削除。子タスクがある場合は件数を返して削除しない。</summary>
    public int CountChildren(int taskId)
        => _db.ExecuteScalar<int>("SELECT COUNT(*) FROM dbo.t_task WHERE parent_task_id = @taskId AND is_deleted = 0;", new { taskId });

    public void SoftDelete(int taskId, int operatorUserId)
    {
        const string sql = @"
UPDATE dbo.t_task
SET is_deleted = 1, updated_at = SYSDATETIME(), updated_by = @operatorUserId
WHERE task_id = @taskId;";
        _db.Execute(sql, new { taskId, operatorUserId });
    }

    /// <summary>親タスクの期間・工数・進捗を子タスクから再集計する。</summary>
    public void RecalculateParent(int parentTaskId)
    {
        const string sql = @"
UPDATE p
SET planned_start_date = c.min_start,
    planned_end_date   = c.max_end,
    actual_start_date  = c.min_actual_start,
    actual_end_date    = CASE WHEN c.open_count = 0 THEN c.max_actual_end ELSE NULL END,
    estimate_hours     = c.sum_estimate,
    actual_hours       = c.sum_actual,
    progress_rate      = CASE WHEN c.sum_estimate = 0 THEN c.avg_progress
                              ELSE CAST(ROUND(c.weighted_progress / c.sum_estimate, 0) AS int) END,
    updated_at         = SYSDATETIME()
FROM dbo.t_task p
INNER JOIN (
    SELECT parent_task_id,
           MIN(planned_start_date) AS min_start,
           MAX(planned_end_date)   AS max_end,
           MIN(actual_start_date)  AS min_actual_start,
           MAX(actual_end_date)    AS max_actual_end,
           SUM(estimate_hours)     AS sum_estimate,
           SUM(actual_hours)       AS sum_actual,
           SUM(estimate_hours * progress_rate) AS weighted_progress,
           AVG(progress_rate)      AS avg_progress,
           SUM(CASE WHEN actual_end_date IS NULL THEN 1 ELSE 0 END) AS open_count
    FROM dbo.t_task
    WHERE parent_task_id = @parentTaskId AND is_deleted = 0
    GROUP BY parent_task_id
) c ON c.parent_task_id = p.task_id
WHERE p.task_id = @parentTaskId;";
        _db.Execute(sql, new { parentTaskId });
    }

    // ------------------------------------------------------------------ 依存関係
    private const string DependencySelect = @"
SELECT d.dependency_id, d.predecessor_task_id, d.successor_task_id, d.dependency_type, d.lag_days,
       pre.task_code AS predecessor_code, pre.title AS predecessor_title,
       suc.task_code AS successor_code,   suc.title AS successor_title
FROM dbo.t_task_dependency d
INNER JOIN dbo.t_task pre ON pre.task_id = d.predecessor_task_id
INNER JOIN dbo.t_task suc ON suc.task_id = d.successor_task_id
WHERE pre.is_deleted = 0 AND suc.is_deleted = 0";

    public List<TaskDependency> GetAllDependencies()
        => _db.Query(DependencySelect + " ORDER BY d.dependency_id;", MapDependency);

    public List<TaskDependency> GetDependenciesOf(int taskId)
        => _db.Query(DependencySelect + " AND (d.predecessor_task_id = @taskId OR d.successor_task_id = @taskId) ORDER BY d.dependency_id;",
            MapDependency, new { taskId });

    public int AddDependency(int predecessorTaskId, int successorTaskId, string dependencyType, int lagDays, int operatorUserId)
    {
        const string sql = @"
INSERT INTO dbo.t_task_dependency(predecessor_task_id, successor_task_id, dependency_type, lag_days, created_by)
OUTPUT INSERTED.dependency_id
VALUES(@predecessorTaskId, @successorTaskId, @dependencyType, @lagDays, @operatorUserId);";
        return _db.ExecuteScalar<int>(sql, new { predecessorTaskId, successorTaskId, dependencyType, lagDays, operatorUserId });
    }

    public void RemoveDependency(int dependencyId)
        => _db.Execute("DELETE FROM dbo.t_task_dependency WHERE dependency_id = @dependencyId;", new { dependencyId });

    public bool ExistsDependency(int predecessorTaskId, int successorTaskId)
        => _db.ExecuteScalar<int>(@"
SELECT COUNT(*) FROM dbo.t_task_dependency
WHERE (predecessor_task_id = @predecessorTaskId AND successor_task_id = @successorTaskId)
   OR (predecessor_task_id = @successorTaskId   AND successor_task_id = @predecessorTaskId);",
            new { predecessorTaskId, successorTaskId }) > 0;

    private static TaskDependency MapDependency(SqlDataReader r) => new()
    {
        DependencyId = r.GetInt("dependency_id"),
        PredecessorTaskId = r.GetInt("predecessor_task_id"),
        SuccessorTaskId = r.GetInt("successor_task_id"),
        DependencyType = r.GetStringOrEmpty("dependency_type"),
        LagDays = r.GetIntOrDefault("lag_days"),
        PredecessorCode = r.GetStringOrEmpty("predecessor_code"),
        PredecessorTitle = r.GetStringOrEmpty("predecessor_title"),
        SuccessorCode = r.GetStringOrEmpty("successor_code"),
        SuccessorTitle = r.GetStringOrEmpty("successor_title"),
    };

    internal static TaskItem MapTask(SqlDataReader r) => new()
    {
        TaskId = r.GetInt("task_id"),
        TaskCode = r.GetStringOrEmpty("task_code"),
        Title = r.GetStringOrEmpty("title"),
        Description = r.GetNullableString("description"),
        AppId = r.GetNullableInt("app_id"),
        AppCode = r.GetStringOrEmpty("app_code"),
        AppName = r.GetStringOrEmpty("app_name"),
        ParentTaskId = r.GetNullableInt("parent_task_id"),
        ParentTitle = r.GetStringOrEmpty("parent_title"),
        CategoryId = r.GetInt("category_id"),
        CategoryName = r.GetStringOrEmpty("category_name"),
        CategoryColor = r.GetStringOrEmpty("category_color"),
        StatusId = r.GetInt("status_id"),
        StatusCode = r.GetStringOrEmpty("status_code"),
        StatusName = r.GetStringOrEmpty("status_name"),
        StatusKindCode = r.GetStringOrEmpty("status_kind"),
        StatusColor = r.GetStringOrEmpty("status_color"),
        Priority = r.GetIntOrDefault("priority", 2),
        AssigneeUserId = r.GetNullableInt("assignee_user_id"),
        AssigneeName = r.GetStringOrEmpty("assignee_name"),
        RequesterUserId = r.GetNullableInt("requester_user_id"),
        RequesterName = r.GetStringOrEmpty("requester_name"),
        DepartmentName = r.GetStringOrEmpty("department_name"),
        PlannedStartDate = r.GetNullableDateTime("planned_start_date"),
        PlannedEndDate = r.GetNullableDateTime("planned_end_date"),
        ActualStartDate = r.GetNullableDateTime("actual_start_date"),
        ActualEndDate = r.GetNullableDateTime("actual_end_date"),
        ProgressRate = r.GetIntOrDefault("progress_rate"),
        EstimateHours = r.GetDecimalOrZero("estimate_hours"),
        ActualHours = r.GetDecimalOrZero("actual_hours"),
        IsMilestone = r.GetBoolOrFalse("is_milestone"),
        SortOrder = r.GetIntOrDefault("sort_order", 100),
        CommentCount = r.GetIntOrDefault("comment_count"),
        UnreadCommentCount = r.HasColumn("unread_count") ? r.GetIntOrDefault("unread_count") : 0,
        DelayDays = r.GetIntOrDefault("delay_days"),
        CreatedAt = r.GetDateTimeOrMin("created_at"),
        UpdatedAt = r.GetDateTimeOrMin("updated_at"),
        RowVersion = r.HasColumn("row_version") ? r.GetBytesOrNull("row_version") : null,
    };

    private static string ToKindCode(StatusKind kind) => kind switch
    {
        StatusKind.NotStarted => "NOT_STARTED",
        StatusKind.InProgress => "IN_PROGRESS",
        StatusKind.Done => "DONE",
        StatusKind.Suspended => "SUSPENDED",
        _ => "CANCELED",
    };
}
