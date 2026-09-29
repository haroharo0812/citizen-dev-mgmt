namespace CitizenDevMgmt.Core.Models;

/// <summary>タスク状態の区分。個々の状態（要件定義・開発中など）を集計上の5区分に正規化したもの。</summary>
public enum StatusKind
{
    /// <summary>未着手</summary>
    NotStarted,
    /// <summary>進行中</summary>
    InProgress,
    /// <summary>完了</summary>
    Done,
    /// <summary>保留</summary>
    Suspended,
    /// <summary>中止</summary>
    Canceled,
}

/// <summary>利用者の役割。</summary>
public enum UserRole
{
    /// <summary>システム管理者</summary>
    Admin,
    /// <summary>推進事務局（全タスクの管理が可能）</summary>
    Pm,
    /// <summary>市民開発者</summary>
    Developer,
    /// <summary>レビュア</summary>
    Reviewer,
    /// <summary>閲覧のみ</summary>
    Viewer,
}

public static class EnumMap
{
    public static StatusKind ToStatusKind(string? value) => value switch
    {
        "NOT_STARTED" => StatusKind.NotStarted,
        "IN_PROGRESS" => StatusKind.InProgress,
        "DONE" => StatusKind.Done,
        "SUSPENDED" => StatusKind.Suspended,
        "CANCELED" => StatusKind.Canceled,
        _ => StatusKind.NotStarted,
    };

    public static UserRole ToUserRole(string? value) => value switch
    {
        "ADMIN" => UserRole.Admin,
        "PM" => UserRole.Pm,
        "DEV" => UserRole.Developer,
        "REVIEWER" => UserRole.Reviewer,
        "VIEWER" => UserRole.Viewer,
        _ => UserRole.Viewer,
    };

    public static string ToRoleName(UserRole role) => role switch
    {
        UserRole.Admin => "システム管理者",
        UserRole.Pm => "推進事務局",
        UserRole.Developer => "市民開発者",
        UserRole.Reviewer => "レビュア",
        _ => "閲覧のみ",
    };

    public static string ToStatusKindName(StatusKind kind) => kind switch
    {
        StatusKind.NotStarted => "未着手",
        StatusKind.InProgress => "進行中",
        StatusKind.Done => "完了",
        StatusKind.Suspended => "保留",
        _ => "中止",
    };

    public static string ToPriorityName(int priority) => priority switch
    {
        1 => "高",
        2 => "中",
        _ => "低",
    };

    public static string ToLifecycleName(string? code) => code switch
    {
        "PLAN" => "企画",
        "DEV" => "開発中",
        "PILOT" => "試行",
        "PROD" => "本番稼働",
        "SUSPENDED" => "一時停止",
        "RETIRED" => "廃止",
        _ => code ?? string.Empty,
    };

    public static string ToRiskName(string? code) => code switch
    {
        "LOW" => "低",
        "MID" => "中",
        "HIGH" => "高",
        _ => code ?? string.Empty,
    };
}

/// <summary>部署。</summary>
public sealed class Department
{
    public int DepartmentId { get; set; }
    public string DepartmentCode { get; set; } = string.Empty;
    public string DepartmentName { get; set; } = string.Empty;
    public int DisplayOrder { get; set; }
    public bool IsActive { get; set; } = true;

    public override string ToString() => DepartmentName;
}

/// <summary>利用者。</summary>
public sealed class UserAccount
{
    public int UserId { get; set; }
    public string LoginId { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public int? DepartmentId { get; set; }
    public string DepartmentName { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string RoleCode { get; set; } = "DEV";
    public bool IsActive { get; set; } = true;

    public UserRole Role => EnumMap.ToUserRole(RoleCode);
    public string RoleName => EnumMap.ToRoleName(Role);

    /// <summary>タスクやアプリを登録・更新できる役割か。</summary>
    public bool CanEdit => Role is UserRole.Admin or UserRole.Pm or UserRole.Developer or UserRole.Reviewer;

    /// <summary>マスタ保守が行える役割か。</summary>
    public bool CanManageMaster => Role is UserRole.Admin or UserRole.Pm;

    public override string ToString() => UserName;
}

/// <summary>目的別カテゴリ。</summary>
public sealed class Category
{
    public int CategoryId { get; set; }
    public string CategoryCode { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public string? PurposeNote { get; set; }
    public string ColorHex { get; set; } = "#4A7EBB";
    public int DisplayOrder { get; set; }
    public bool IsActive { get; set; } = true;

    public override string ToString() => CategoryName;
}

/// <summary>開発プラットフォーム。</summary>
public sealed class PlatformItem
{
    public int PlatformId { get; set; }
    public string PlatformCode { get; set; } = string.Empty;
    public string PlatformName { get; set; } = string.Empty;
    public string? VendorName { get; set; }
    public int DisplayOrder { get; set; }
    public bool IsActive { get; set; } = true;

    public override string ToString() => PlatformName;
}

/// <summary>タスク状態。</summary>
public sealed class TaskStatusDef
{
    public int StatusId { get; set; }
    public string StatusCode { get; set; } = string.Empty;
    public string StatusName { get; set; } = string.Empty;
    public string StatusKindCode { get; set; } = "NOT_STARTED";
    public string ColorHex { get; set; } = "#808080";
    public int DisplayOrder { get; set; }
    public bool IsActive { get; set; } = true;

    public StatusKind Kind => EnumMap.ToStatusKind(StatusKindCode);

    public override string ToString() => StatusName;
}
