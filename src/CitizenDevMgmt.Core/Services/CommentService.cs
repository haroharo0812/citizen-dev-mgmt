using CitizenDevMgmt.Core.Models;
using CitizenDevMgmt.Core.Repositories;

namespace CitizenDevMgmt.Core.Services;

public sealed record CommentResult(bool Success, string Message, long CommentId = 0);

/// <summary>タスクチャット（要件④）の業務ロジック。</summary>
public sealed class CommentService
{
    public const int MaxBodyLength = 4000;

    private readonly CommentRepository _comments;

    public CommentService(CommentRepository comments) => _comments = comments;

    /// <summary>
    /// タスクのチャットを取得し、未読フラグを設定して返す。
    /// </summary>
    public List<TaskComment> GetThread(int taskId, int currentUserId)
    {
        var lastRead = _comments.GetLastReadCommentId(taskId, currentUserId);
        var comments = _comments.GetByTask(taskId);
        foreach (var comment in comments)
        {
            comment.IsUnread = comment.UserId != currentUserId
                               && (lastRead is null || comment.CommentId > lastRead.Value);
        }

        return comments;
    }

    public CommentResult Post(int taskId, UserAccount user, string body, long? parentCommentId = null)
    {
        if (taskId <= 0)
        {
            return new CommentResult(false, "タスクが特定できません。先にタスクを保存してください。");
        }

        var text = (body ?? string.Empty).TrimEnd();
        if (string.IsNullOrWhiteSpace(text))
        {
            return new CommentResult(false, "メッセージを入力してください。");
        }

        if (text.Length > MaxBodyLength)
        {
            return new CommentResult(false, $"メッセージは{MaxBodyLength}文字以内で入力してください。（現在 {text.Length} 文字）");
        }

        if (user.Role == UserRole.Viewer)
        {
            return new CommentResult(false, "閲覧のみの利用者はチャットに投稿できません。");
        }

        var id = _comments.Insert(taskId, user.UserId, text, parentCommentId);
        _comments.MarkAsRead(taskId, user.UserId);
        return new CommentResult(true, "投稿しました。", id);
    }

    public CommentResult Edit(long commentId, UserAccount user, string body)
    {
        var comment = _comments.GetById(commentId);
        if (comment is null || comment.IsDeleted)
        {
            return new CommentResult(false, "対象の投稿が見つかりません。");
        }

        if (comment.IsSystem)
        {
            return new CommentResult(false, "システムが自動投稿したメッセージは編集できません。");
        }

        if (comment.UserId != user.UserId)
        {
            return new CommentResult(false, "自分の投稿のみ編集できます。");
        }

        var text = (body ?? string.Empty).TrimEnd();
        if (string.IsNullOrWhiteSpace(text))
        {
            return new CommentResult(false, "メッセージを入力してください。");
        }

        if (text.Length > MaxBodyLength)
        {
            return new CommentResult(false, $"メッセージは{MaxBodyLength}文字以内で入力してください。");
        }

        _comments.Update(commentId, text);
        return new CommentResult(true, "投稿を更新しました。", commentId);
    }

    public CommentResult Delete(long commentId, UserAccount user)
    {
        var comment = _comments.GetById(commentId);
        if (comment is null || comment.IsDeleted)
        {
            return new CommentResult(false, "対象の投稿が見つかりません。");
        }

        var isOwn = comment.UserId == user.UserId;
        if (!isOwn && !user.CanManageMaster)
        {
            return new CommentResult(false, "自分の投稿、または管理者・推進事務局のみ削除できます。");
        }

        _comments.SoftDelete(commentId);
        return new CommentResult(true, "投稿を削除しました。", commentId);
    }

    public void MarkAsRead(int taskId, int userId) => _comments.MarkAsRead(taskId, userId);

    public Dictionary<int, int> GetUnreadCounts(int userId) => _comments.GetUnreadCounts(userId);

    public int GetTotalUnreadCount(int userId) => _comments.GetTotalUnreadCount(userId);

    public List<(TaskComment Comment, string TaskCode, string TaskTitle)> GetRecent(int maxCount)
        => _comments.GetRecentWithTask(maxCount);
}
