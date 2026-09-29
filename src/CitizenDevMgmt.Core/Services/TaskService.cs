using CitizenDevMgmt.Core.Models;
using CitizenDevMgmt.Core.Repositories;

namespace CitizenDevMgmt.Core.Services;

public sealed record SaveResult(bool Success, int TaskId, string Message, ValidationResult Validation)
{
    public static SaveResult Failure(ValidationResult validation)
        => new(false, 0, validation.ErrorText, validation);
}

/// <summary>
/// タスクの登録・更新・削除。入力チェック、変更履歴の記録、状態変更のチャット自動投稿をまとめて行う。
/// </summary>
public sealed class TaskService
{
    private readonly TaskRepository _tasks;
    private readonly HistoryRepository _histories;
    private readonly CommentRepository _comments;
    private readonly MasterRepository _masters;

    public TaskService(TaskRepository tasks, HistoryRepository histories, CommentRepository comments, MasterRepository masters)
    {
        _tasks = tasks;
        _histories = histories;
        _comments = comments;
        _masters = masters;
    }

    /// <summary>状態変更時にチャットへ自動投稿するかどうか。</summary>
    public bool PostSystemComments { get; set; } = true;

    public List<TaskItem> Search(TaskSearchCondition condition, int currentUserId) => _tasks.Search(condition, currentUserId);

    public TaskItem? GetById(int taskId, int currentUserId) => _tasks.GetById(taskId, currentUserId);

    public List<TaskItem> GetChildren(int parentTaskId, int currentUserId) => _tasks.GetChildren(parentTaskId, currentUserId);

    public string GenerateTaskCode() => _tasks.GenerateTaskCode();

    /// <summary>
    /// タスクを保存する。TaskId が 0 なら新規登録、それ以外は更新。
    /// </summary>
    public SaveResult Save(TaskItem task, UserAccount user, DateTime? today = null)
    {
        var now = today ?? DateTime.Today;
        var statuses = _masters.GetStatuses(includeInactive: true);
        var status = statuses.FirstOrDefault(s => s.StatusId == task.StatusId);
        var kind = status?.Kind ?? StatusKind.NotStarted;

        var isParent = task.TaskId != 0 && _tasks.CountChildren(task.TaskId) > 0;

        TaskValidator.Normalize(task, kind, now);
        var validation = TaskValidator.Validate(task, kind, isParent);

        if (!user.CanEdit)
        {
            validation.Errors.Add("この操作を行う権限がありません（閲覧のみの利用者です）。");
        }

        if (string.IsNullOrWhiteSpace(task.TaskCode))
        {
            task.TaskCode = _tasks.GenerateTaskCode();
        }
        else if (_tasks.ExistsTaskCode(task.TaskCode, task.TaskId))
        {
            validation.Errors.Add($"タスクコード「{task.TaskCode}」は既に使用されています。");
        }

        if (task.ParentTaskId.HasValue && task.TaskId != 0 && isParent)
        {
            validation.Errors.Add("子タスクを持つタスクに、さらに親タスクを設定することはできません。");
        }

        if (!validation.IsValid)
        {
            return SaveResult.Failure(validation);
        }

        if (task.TaskId == 0)
        {
            var newId = _tasks.Insert(task, user.UserId);
            _histories.Insert(newId, "INSERT", null, null, $"{task.TaskCode} {task.Title}", user.UserId);

            if (task.ParentTaskId.HasValue)
            {
                _tasks.RecalculateParent(task.ParentTaskId.Value);
            }

            return new SaveResult(true, newId, $"タスク「{task.Title}」を登録しました。", validation);
        }

        var original = _tasks.GetById(task.TaskId, user.UserId);
        if (original is null)
        {
            validation.Errors.Add("更新対象のタスクが見つかりません。既に削除された可能性があります。");
            return SaveResult.Failure(validation);
        }

        _tasks.Update(task, user.UserId);

        var changes = BuildHistoryEntries(original, task, user.UserId);
        _histories.InsertMany(changes);

        if (PostSystemComments && original.StatusId != task.StatusId)
        {
            var newStatusName = status?.StatusName ?? task.StatusName;
            _comments.Insert(task.TaskId, user.UserId,
                $"状態を「{original.StatusName}」から「{newStatusName}」へ変更しました。（進捗 {task.ProgressRate}%）",
                parentCommentId: null, isSystem: true);
        }

        foreach (var parentId in new[] { original.ParentTaskId, task.ParentTaskId }.Where(x => x.HasValue).Select(x => x!.Value).Distinct())
        {
            _tasks.RecalculateParent(parentId);
        }

        var message = changes.Count == 0
            ? "変更はありませんでした。"
            : $"タスク「{task.Title}」を更新しました。（{changes.Count}項目）";
        return new SaveResult(true, task.TaskId, message, validation);
    }

    /// <summary>タスクを削除（論理削除）する。子タスクがある場合は削除できない。</summary>
    public SaveResult Delete(int taskId, UserAccount user)
    {
        var validation = new ValidationResult();
        if (!user.CanEdit)
        {
            validation.Errors.Add("この操作を行う権限がありません。");
            return SaveResult.Failure(validation);
        }

        var task = _tasks.GetById(taskId, user.UserId);
        if (task is null)
        {
            validation.Errors.Add("対象のタスクが見つかりません。");
            return SaveResult.Failure(validation);
        }

        var childCount = _tasks.CountChildren(taskId);
        if (childCount > 0)
        {
            validation.Errors.Add($"このタスクには子タスクが{childCount}件あります。先に子タスクを削除してください。");
            return SaveResult.Failure(validation);
        }

        _tasks.SoftDelete(taskId, user.UserId);
        _histories.Insert(taskId, "DELETE", null, $"{task.TaskCode} {task.Title}", null, user.UserId);

        if (task.ParentTaskId.HasValue)
        {
            _tasks.RecalculateParent(task.ParentTaskId.Value);
        }

        return new SaveResult(true, taskId, $"タスク「{task.Title}」を削除しました。", validation);
    }

    /// <summary>進捗率だけを更新する（一覧画面のインライン更新用）。</summary>
    public SaveResult UpdateProgress(int taskId, int progressRate, UserAccount user)
    {
        var validation = new ValidationResult();
        if (!user.CanEdit)
        {
            validation.Errors.Add("この操作を行う権限がありません。");
            return SaveResult.Failure(validation);
        }

        var task = _tasks.GetById(taskId, user.UserId);
        if (task is null)
        {
            validation.Errors.Add("対象のタスクが見つかりません。");
            return SaveResult.Failure(validation);
        }

        if (progressRate is < 0 or > 100)
        {
            validation.Errors.Add("進捗率は0～100の範囲で入力してください。");
            return SaveResult.Failure(validation);
        }

        var old = task.ProgressRate;
        task.ProgressRate = progressRate;
        _tasks.Update(task, user.UserId);
        _histories.Insert(taskId, "UPDATE", "progress_rate", old.ToString(), progressRate.ToString(), user.UserId);

        if (task.ParentTaskId.HasValue)
        {
            _tasks.RecalculateParent(task.ParentTaskId.Value);
        }

        return new SaveResult(true, taskId, $"進捗率を{progressRate}%に更新しました。", validation);
    }

    // ------------------------------------------------------------------ 依存関係
    public List<TaskDependency> GetDependenciesOf(int taskId) => _tasks.GetDependenciesOf(taskId);

    public List<TaskDependency> GetAllDependencies() => _tasks.GetAllDependencies();

    public SaveResult AddDependency(int predecessorTaskId, int successorTaskId, string dependencyType, int lagDays, UserAccount user)
    {
        var validation = new ValidationResult();
        if (!user.CanEdit)
        {
            validation.Errors.Add("この操作を行う権限がありません。");
            return SaveResult.Failure(validation);
        }

        if (predecessorTaskId == successorTaskId)
        {
            validation.Errors.Add("同じタスクを先行・後続に指定することはできません。");
            return SaveResult.Failure(validation);
        }

        if (_tasks.ExistsDependency(predecessorTaskId, successorTaskId))
        {
            validation.Errors.Add("同じ組み合わせの依存関係が既に登録されています。");
            return SaveResult.Failure(validation);
        }

        if (ScheduleAnalyzer.WouldCreateCycle(_tasks.GetAllDependencies(), predecessorTaskId, successorTaskId))
        {
            validation.Errors.Add("この依存関係を追加すると循環参照になります。");
            return SaveResult.Failure(validation);
        }

        var id = _tasks.AddDependency(predecessorTaskId, successorTaskId, dependencyType, lagDays, user.UserId);
        return new SaveResult(true, id, "依存関係を追加しました。", validation);
    }

    public void RemoveDependency(int dependencyId) => _tasks.RemoveDependency(dependencyId);

    // ------------------------------------------------------------------ 履歴
    public List<TaskHistoryEntry> GetHistory(int taskId) => _histories.GetByTask(taskId);

    /// <summary>更新前後を比較して履歴エントリを作る。</summary>
    internal static List<TaskHistoryEntry> BuildHistoryEntries(TaskItem original, TaskItem updated, int userId)
    {
        var entries = new List<TaskHistoryEntry>();

        void Compare(string field, string? oldValue, string? newValue)
        {
            oldValue ??= string.Empty;
            newValue ??= string.Empty;
            if (!string.Equals(oldValue, newValue, StringComparison.Ordinal))
            {
                entries.Add(new TaskHistoryEntry
                {
                    TaskId = updated.TaskId,
                    Operation = "UPDATE",
                    FieldName = field,
                    OldValue = oldValue,
                    NewValue = newValue,
                    ChangedBy = userId,
                });
            }
        }

        static string D(DateTime? value) => value?.ToString("yyyy/MM/dd") ?? string.Empty;

        Compare("task_code", original.TaskCode, updated.TaskCode);
        Compare("title", original.Title, updated.Title);
        Compare("description", original.Description, updated.Description);
        Compare("category_id", NameOrId(original.CategoryName, original.CategoryId), NameOrId(updated.CategoryName, updated.CategoryId));
        Compare("status_id", NameOrId(original.StatusName, original.StatusId), NameOrId(updated.StatusName, updated.StatusId));
        Compare("priority", original.PriorityName, updated.PriorityName);
        Compare("assignee_user_id", NameOrId(original.AssigneeName, original.AssigneeUserId), NameOrId(updated.AssigneeName, updated.AssigneeUserId));
        Compare("requester_user_id", NameOrId(original.RequesterName, original.RequesterUserId), NameOrId(updated.RequesterName, updated.RequesterUserId));
        Compare("app_id", NameOrId(original.AppName, original.AppId), NameOrId(updated.AppName, updated.AppId));
        Compare("parent_task_id", NameOrId(original.ParentTitle, original.ParentTaskId), NameOrId(updated.ParentTitle, updated.ParentTaskId));
        Compare("planned_start_date", D(original.PlannedStartDate), D(updated.PlannedStartDate));
        Compare("planned_end_date", D(original.PlannedEndDate), D(updated.PlannedEndDate));
        Compare("actual_start_date", D(original.ActualStartDate), D(updated.ActualStartDate));
        Compare("actual_end_date", D(original.ActualEndDate), D(updated.ActualEndDate));
        Compare("progress_rate", original.ProgressRate.ToString(), updated.ProgressRate.ToString());
        Compare("estimate_hours", original.EstimateHours.ToString("0.##"), updated.EstimateHours.ToString("0.##"));
        Compare("actual_hours", original.ActualHours.ToString("0.##"), updated.ActualHours.ToString("0.##"));
        Compare("is_milestone", original.IsMilestone ? "あり" : "なし", updated.IsMilestone ? "あり" : "なし");

        return entries;
    }

    private static string NameOrId(string? name, int? id)
    {
        if (!string.IsNullOrWhiteSpace(name))
        {
            return name!;
        }

        return id.HasValue ? id.Value.ToString() : string.Empty;
    }
}
