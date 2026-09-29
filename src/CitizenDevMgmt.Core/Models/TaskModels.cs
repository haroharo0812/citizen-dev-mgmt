namespace CitizenDevMgmt.Core.Models;

/// <summary>市民開発アプリ（台帳）。</summary>
public sealed class AppItem
{
    public int AppId { get; set; }
    public string AppCode { get; set; } = string.Empty;
    public string AppName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int? DepartmentId { get; set; }
    public string DepartmentName { get; set; } = string.Empty;
    public int? OwnerUserId { get; set; }
    public string OwnerName { get; set; } = string.Empty;
    public int? DeveloperUserId { get; set; }
    public string DeveloperName { get; set; } = string.Empty;
    public int? PlatformId { get; set; }
    public string PlatformName { get; set; } = string.Empty;
    public int? CategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public string LifecycleStatus { get; set; } = "PLAN";
    public string RiskLevel { get; set; } = "LOW";
    public int UserCount { get; set; }
    public DateTime? ReleasedOn { get; set; }
    public DateTime? LastReviewOn { get; set; }
    public DateTime? NextReviewOn { get; set; }
    public bool IsActive { get; set; } = true;

    public int TaskCount { get; set; }
    public int DoneTaskCount { get; set; }
    public decimal EstimateHours { get; set; }
    public decimal ActualHours { get; set; }

    public string LifecycleName => EnumMap.ToLifecycleName(LifecycleStatus);
    public string RiskName => EnumMap.ToRiskName(RiskLevel);

    /// <summary>棚卸（レビュー）期限を過ぎているか。</summary>
    public bool IsReviewOverdue(DateTime today) => NextReviewOn.HasValue && NextReviewOn.Value.Date < today.Date;

    public override string ToString() => $"{AppCode} {AppName}";
}

/// <summary>タスク。</summary>
public sealed class TaskItem
{
    public int TaskId { get; set; }
    public string TaskCode { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }

    public int? AppId { get; set; }
    public string AppCode { get; set; } = string.Empty;
    public string AppName { get; set; } = string.Empty;

    public int? ParentTaskId { get; set; }
    public string ParentTitle { get; set; } = string.Empty;

    public int CategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public string CategoryColor { get; set; } = "#4A7EBB";

    public int StatusId { get; set; }
    public string StatusCode { get; set; } = string.Empty;
    public string StatusName { get; set; } = string.Empty;
    public string StatusKindCode { get; set; } = "NOT_STARTED";
    public string StatusColor { get; set; } = "#808080";

    public int Priority { get; set; } = 2;

    public int? AssigneeUserId { get; set; }
    public string AssigneeName { get; set; } = string.Empty;
    public int? RequesterUserId { get; set; }
    public string RequesterName { get; set; } = string.Empty;
    public string DepartmentName { get; set; } = string.Empty;

    public DateTime? PlannedStartDate { get; set; }
    public DateTime? PlannedEndDate { get; set; }
    public DateTime? ActualStartDate { get; set; }
    public DateTime? ActualEndDate { get; set; }

    public int ProgressRate { get; set; }
    public decimal EstimateHours { get; set; }
    public decimal ActualHours { get; set; }
    public bool IsMilestone { get; set; }
    public int SortOrder { get; set; } = 100;

    public int CommentCount { get; set; }
    public int UnreadCommentCount { get; set; }
    public int DelayDays { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public byte[]? RowVersion { get; set; }

    public StatusKind Kind => EnumMap.ToStatusKind(StatusKindCode);
    public string PriorityName => EnumMap.ToPriorityName(Priority);
    public bool IsParent => !ParentTaskId.HasValue;
    public bool IsDelayed => DelayDays > 0;
    public bool IsClosed => Kind is StatusKind.Done or StatusKind.Canceled;

    /// <summary>予定工数に対する実績工数の比率（予定0なら0）。</summary>
    public decimal HoursRatio => EstimateHours <= 0 ? 0m : Math.Round(ActualHours / EstimateHours * 100m, 1);

    /// <summary>一覧の表示用タイトル（子タスクはインデント）。</summary>
    public string DisplayTitle => ParentTaskId.HasValue ? "　└ " + Title : Title;

    public TaskItem Clone() => (TaskItem)MemberwiseClone();

    public override string ToString() => $"{TaskCode} {Title}";
}

/// <summary>タスクの依存関係。</summary>
public sealed class TaskDependency
{
    public int DependencyId { get; set; }
    public int PredecessorTaskId { get; set; }
    public string PredecessorCode { get; set; } = string.Empty;
    public string PredecessorTitle { get; set; } = string.Empty;
    public int SuccessorTaskId { get; set; }
    public string SuccessorCode { get; set; } = string.Empty;
    public string SuccessorTitle { get; set; } = string.Empty;
    public string DependencyType { get; set; } = "FS";
    public int LagDays { get; set; }

    public string DependencyTypeName => DependencyType switch
    {
        "FS" => "終了→開始 (FS)",
        "SS" => "開始→開始 (SS)",
        "FF" => "終了→終了 (FF)",
        "SF" => "開始→終了 (SF)",
        _ => DependencyType,
    };
}

/// <summary>タスクチャットの1件。</summary>
public sealed class TaskComment
{
    public long CommentId { get; set; }
    public int TaskId { get; set; }
    public long? ParentCommentId { get; set; }
    public int UserId { get; set; }
    public string UserName { get; set; } = string.Empty;
    public string RoleCode { get; set; } = string.Empty;
    public string DepartmentName { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public DateTime PostedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public bool IsEdited { get; set; }
    public bool IsSystem { get; set; }
    public bool IsDeleted { get; set; }

    /// <summary>この投稿が未読かどうか（表示側で設定）。</summary>
    public bool IsUnread { get; set; }

    public override string ToString() => $"[{PostedAt:yyyy/MM/dd HH:mm}] {UserName}: {Body}";
}

/// <summary>タスクの変更履歴。</summary>
public sealed class TaskHistoryEntry
{
    public long HistoryId { get; set; }
    public int TaskId { get; set; }
    public string Operation { get; set; } = "UPDATE";
    public string? FieldName { get; set; }
    public string? FieldLabel { get; set; }
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
    public DateTime ChangedAt { get; set; }
    public int? ChangedBy { get; set; }
    public string ChangedByName { get; set; } = string.Empty;

    public string OperationName => Operation switch
    {
        "INSERT" => "登録",
        "UPDATE" => "更新",
        "DELETE" => "削除",
        _ => Operation,
    };
}

/// <summary>タスク一覧の検索条件。</summary>
public sealed class TaskSearchCondition
{
    public string? Keyword { get; set; }
    public int? CategoryId { get; set; }
    public int? StatusId { get; set; }
    public StatusKind? StatusKind { get; set; }
    public int? AssigneeUserId { get; set; }
    public int? AppId { get; set; }
    public int? DepartmentId { get; set; }
    public int? Priority { get; set; }
    public DateTime? PlannedFrom { get; set; }
    public DateTime? PlannedTo { get; set; }
    /// <summary>true のとき、完了・中止を除外する。</summary>
    public bool ExcludeClosed { get; set; }
    /// <summary>true のとき、遅延しているタスクのみ抽出する。</summary>
    public bool OnlyDelayed { get; set; }
    /// <summary>true のとき、親タスク（サマリ行）を除外する。</summary>
    public bool ExcludeParents { get; set; }

    public bool HasAnyCondition =>
        !string.IsNullOrWhiteSpace(Keyword) || CategoryId.HasValue || StatusId.HasValue || StatusKind.HasValue
        || AssigneeUserId.HasValue || AppId.HasValue || DepartmentId.HasValue || Priority.HasValue
        || PlannedFrom.HasValue || PlannedTo.HasValue || ExcludeClosed || OnlyDelayed || ExcludeParents;
}
