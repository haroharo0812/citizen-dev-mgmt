using CitizenDevMgmt.Core.Data;
using CitizenDevMgmt.Core.Models;
using Microsoft.Data.SqlClient;

namespace CitizenDevMgmt.Core.Repositories;

/// <summary>タスクの変更履歴（監査ログ）。</summary>
public sealed class HistoryRepository
{
    private readonly SqlDatabase _db;

    public HistoryRepository(SqlDatabase db) => _db = db;

    public List<TaskHistoryEntry> GetByTask(int taskId)
        => _db.Query(@"
SELECT h.history_id, h.task_id, h.operation, h.field_name, h.old_value, h.new_value,
       h.changed_at, h.changed_by, ISNULL(u.user_name, N'') AS changed_by_name
FROM dbo.t_task_history h
LEFT JOIN dbo.m_user u ON u.user_id = h.changed_by
WHERE h.task_id = @taskId
ORDER BY h.changed_at DESC, h.history_id DESC;", MapHistory, new { taskId });

    public void Insert(int taskId, string operation, string? fieldName, string? oldValue, string? newValue, int? changedBy)
        => _db.Execute(@"
INSERT INTO dbo.t_task_history(task_id, operation, field_name, old_value, new_value, changed_at, changed_by)
VALUES(@taskId, @operation, @fieldName, @oldValue, @newValue, SYSDATETIME(), @changedBy);",
            new { taskId, operation, fieldName, oldValue = Trim(oldValue), newValue = Trim(newValue), changedBy });

    public void InsertMany(IEnumerable<TaskHistoryEntry> entries)
    {
        var list = entries.ToList();
        if (list.Count == 0)
        {
            return;
        }

        _db.RunInTransaction((connection, transaction) =>
        {
            foreach (var entry in list)
            {
                SqlDatabase.Execute(connection, transaction, @"
INSERT INTO dbo.t_task_history(task_id, operation, field_name, old_value, new_value, changed_at, changed_by)
VALUES(@taskId, @operation, @fieldName, @oldValue, @newValue, SYSDATETIME(), @changedBy);", new
                {
                    taskId = entry.TaskId,
                    operation = entry.Operation,
                    fieldName = entry.FieldName,
                    oldValue = Trim(entry.OldValue),
                    newValue = Trim(entry.NewValue),
                    changedBy = entry.ChangedBy,
                });
            }
        });
    }

    private static string? Trim(string? value)
        => value is { Length: > 400 } ? value[..400] : value;

    private static TaskHistoryEntry MapHistory(SqlDataReader r) => new()
    {
        HistoryId = r.GetLong("history_id"),
        TaskId = r.GetInt("task_id"),
        Operation = r.GetStringOrEmpty("operation"),
        FieldName = r.GetNullableString("field_name"),
        FieldLabel = FieldLabels.TryGetValue(r.GetStringOrEmpty("field_name"), out var label) ? label : r.GetNullableString("field_name"),
        OldValue = r.GetNullableString("old_value"),
        NewValue = r.GetNullableString("new_value"),
        ChangedAt = r.GetDateTimeOrMin("changed_at"),
        ChangedBy = r.GetNullableInt("changed_by"),
        ChangedByName = r.GetStringOrEmpty("changed_by_name"),
    };

    /// <summary>履歴に記録する項目名の日本語ラベル。</summary>
    public static readonly Dictionary<string, string> FieldLabels = new()
    {
        ["title"] = "件名",
        ["description"] = "内容",
        ["category_id"] = "カテゴリ",
        ["status_id"] = "状態",
        ["priority"] = "優先度",
        ["assignee_user_id"] = "担当者",
        ["requester_user_id"] = "依頼者",
        ["app_id"] = "対象アプリ",
        ["parent_task_id"] = "親タスク",
        ["planned_start_date"] = "予定開始日",
        ["planned_end_date"] = "予定終了日",
        ["actual_start_date"] = "実績開始日",
        ["actual_end_date"] = "実績終了日",
        ["progress_rate"] = "進捗率",
        ["estimate_hours"] = "予定工数",
        ["actual_hours"] = "実績工数",
        ["is_milestone"] = "マイルストーン",
        ["sort_order"] = "表示順",
        ["task_code"] = "タスクコード",
    };
}
