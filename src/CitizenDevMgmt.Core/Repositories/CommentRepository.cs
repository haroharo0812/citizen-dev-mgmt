using CitizenDevMgmt.Core.Data;
using CitizenDevMgmt.Core.Models;
using Microsoft.Data.SqlClient;

namespace CitizenDevMgmt.Core.Repositories;

/// <summary>タスクチャット（要件④）の読み書き。</summary>
public sealed class CommentRepository
{
    private readonly SqlDatabase _db;

    public CommentRepository(SqlDatabase db) => _db = db;

    private const string CommentSelect = @"
SELECT c.comment_id, c.task_id, c.parent_comment_id, c.user_id, c.body, c.posted_at,
       c.updated_at, c.is_edited, c.is_system, c.is_deleted,
       u.user_name, u.role_code, ISNULL(d.department_name, N'') AS department_name
FROM dbo.t_task_comment c
INNER JOIN dbo.m_user u      ON u.user_id       = c.user_id
LEFT  JOIN dbo.m_department d ON d.department_id = u.department_id";

    /// <summary>1タスク分のチャットを古い順で取得する。</summary>
    public List<TaskComment> GetByTask(int taskId, bool includeDeleted = false)
        => _db.Query(CommentSelect + @"
WHERE c.task_id = @taskId AND (@includeDeleted = 1 OR c.is_deleted = 0)
ORDER BY c.posted_at, c.comment_id;", MapComment, new { taskId, includeDeleted });

    /// <summary>ダッシュボード用：最新投稿をタスク情報付きで取得する。</summary>
    public List<(TaskComment Comment, string TaskCode, string TaskTitle)> GetRecentWithTask(int maxCount)
        => _db.Query($@"
SELECT TOP ({maxCount}) c.comment_id, c.task_id, c.parent_comment_id, c.user_id, c.body, c.posted_at,
       c.updated_at, c.is_edited, c.is_system, c.is_deleted,
       u.user_name, u.role_code, ISNULL(d.department_name, N'') AS department_name,
       t.title AS task_title, t.task_code
FROM dbo.t_task_comment c
INNER JOIN dbo.m_user u       ON u.user_id       = c.user_id
LEFT  JOIN dbo.m_department d ON d.department_id = u.department_id
INNER JOIN dbo.t_task t       ON t.task_id       = c.task_id
WHERE c.is_deleted = 0 AND t.is_deleted = 0
ORDER BY c.posted_at DESC, c.comment_id DESC;",
            r => (MapComment(r), r.GetStringOrEmpty("task_code"), r.GetStringOrEmpty("task_title")));

    public long Insert(int taskId, int userId, string body, long? parentCommentId = null, bool isSystem = false)
    {
        const string sql = @"
INSERT INTO dbo.t_task_comment(task_id, parent_comment_id, user_id, body, posted_at, is_system)
OUTPUT INSERTED.comment_id
VALUES(@taskId, @parentCommentId, @userId, @body, SYSDATETIME(), @isSystem);";
        return _db.ExecuteScalar<long>(sql, new { taskId, parentCommentId, userId, body, isSystem });
    }

    public void Update(long commentId, string body)
        => _db.Execute(@"
UPDATE dbo.t_task_comment
SET body = @body, updated_at = SYSDATETIME(), is_edited = 1
WHERE comment_id = @commentId;", new { commentId, body });

    public void SoftDelete(long commentId)
        => _db.Execute(@"
UPDATE dbo.t_task_comment
SET is_deleted = 1, updated_at = SYSDATETIME()
WHERE comment_id = @commentId;", new { commentId });

    public TaskComment? GetById(long commentId)
        => _db.Query(CommentSelect + " WHERE c.comment_id = @commentId;", MapComment, new { commentId }).FirstOrDefault();

    /// <summary>指定タスクを既読にする。</summary>
    public void MarkAsRead(int taskId, int userId)
    {
        const string sql = @"
DECLARE @lastId bigint = (SELECT MAX(comment_id) FROM dbo.t_task_comment WHERE task_id = @taskId AND is_deleted = 0);

MERGE dbo.t_task_comment_read AS tgt
USING (SELECT @taskId AS task_id, @userId AS user_id) AS src
   ON tgt.task_id = src.task_id AND tgt.user_id = src.user_id
WHEN MATCHED THEN UPDATE SET last_read_comment_id = @lastId, last_read_at = SYSDATETIME()
WHEN NOT MATCHED THEN INSERT(task_id, user_id, last_read_comment_id, last_read_at)
                      VALUES(@taskId, @userId, @lastId, SYSDATETIME());";
        _db.Execute(sql, new { taskId, userId });
    }

    /// <summary>利用者ごとの未読件数（タスクID→件数）。</summary>
    public Dictionary<int, int> GetUnreadCounts(int userId)
    {
        const string sql = @"
SELECT c.task_id, COUNT(*) AS unread_count
FROM dbo.t_task_comment c
INNER JOIN dbo.t_task t ON t.task_id = c.task_id AND t.is_deleted = 0
LEFT JOIN dbo.t_task_comment_read rd ON rd.task_id = c.task_id AND rd.user_id = @userId
WHERE c.is_deleted = 0
  AND c.user_id <> @userId
  AND (rd.last_read_comment_id IS NULL OR c.comment_id > rd.last_read_comment_id)
GROUP BY c.task_id;";
        return _db.Query(sql, r => (TaskId: r.GetInt("task_id"), Count: r.GetIntOrDefault("unread_count")), new { userId })
                  .ToDictionary(x => x.TaskId, x => x.Count);
    }

    public int GetTotalUnreadCount(int userId)
        => _db.ExecuteScalar<int>(@"
SELECT COUNT(*)
FROM dbo.t_task_comment c
INNER JOIN dbo.t_task t ON t.task_id = c.task_id AND t.is_deleted = 0
LEFT JOIN dbo.t_task_comment_read rd ON rd.task_id = c.task_id AND rd.user_id = @userId
WHERE c.is_deleted = 0 AND c.user_id <> @userId
  AND (rd.last_read_comment_id IS NULL OR c.comment_id > rd.last_read_comment_id);", new { userId });

    /// <summary>利用者が最後に読んだ投稿ID（未読判定の境界）。</summary>
    public long? GetLastReadCommentId(int taskId, int userId)
        => _db.Query("SELECT last_read_comment_id FROM dbo.t_task_comment_read WHERE task_id = @taskId AND user_id = @userId;",
            r => r.GetNullableLong("last_read_comment_id"), new { taskId, userId }).FirstOrDefault();

    private static TaskComment MapComment(SqlDataReader r) => new()
    {
        CommentId = r.GetLong("comment_id"),
        TaskId = r.GetInt("task_id"),
        ParentCommentId = r.GetNullableLong("parent_comment_id"),
        UserId = r.GetInt("user_id"),
        UserName = r.GetStringOrEmpty("user_name"),
        RoleCode = r.GetStringOrEmpty("role_code"),
        DepartmentName = r.GetStringOrEmpty("department_name"),
        Body = r.GetStringOrEmpty("body"),
        PostedAt = r.GetDateTimeOrMin("posted_at"),
        UpdatedAt = r.GetNullableDateTime("updated_at"),
        IsEdited = r.GetBoolOrFalse("is_edited"),
        IsSystem = r.GetBoolOrFalse("is_system"),
        IsDeleted = r.GetBoolOrFalse("is_deleted"),
    };
}
