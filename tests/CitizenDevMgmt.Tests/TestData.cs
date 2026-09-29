using CitizenDevMgmt.Core.Models;

namespace CitizenDevMgmt.Tests;

/// <summary>テスト用のタスク生成ヘルパー。</summary>
internal static class TestData
{
    public static readonly DateTime Today = new(2026, 9, 21);

    public static TaskItem Task(
        int taskId = 1,
        string code = "TSK-0001",
        string title = "テストタスク",
        int categoryId = 1,
        string statusKind = "IN_PROGRESS",
        DateTime? plannedStart = null,
        DateTime? plannedEnd = null,
        DateTime? actualStart = null,
        DateTime? actualEnd = null,
        int progress = 50,
        decimal estimate = 10m,
        decimal actual = 5m,
        bool milestone = false,
        int? parentTaskId = null,
        int? appId = 1,
        DateTime? createdAt = null,
        int delayDays = 0)
        => new()
        {
            TaskId = taskId,
            TaskCode = code,
            Title = title,
            CategoryId = categoryId,
            CategoryName = "業務効率化・自動化",
            CategoryColor = "#2E75B6",
            StatusId = 3,
            StatusName = "開発中",
            StatusKindCode = statusKind,
            PlannedStartDate = plannedStart,
            PlannedEndDate = plannedEnd,
            ActualStartDate = actualStart,
            ActualEndDate = actualEnd,
            ProgressRate = progress,
            EstimateHours = estimate,
            ActualHours = actual,
            IsMilestone = milestone,
            ParentTaskId = parentTaskId,
            AppId = appId,
            CreatedAt = createdAt ?? new DateTime(2026, 1, 5),
            UpdatedAt = createdAt ?? new DateTime(2026, 1, 5),
            DelayDays = delayDays,
        };

    public static TaskDependency Dependency(int predecessor, int successor, string type = "FS", int lag = 0)
        => new()
        {
            DependencyId = predecessor * 100 + successor,
            PredecessorTaskId = predecessor,
            SuccessorTaskId = successor,
            DependencyType = type,
            LagDays = lag,
        };

    public static Category Category(int id, string name, string color = "#2E75B6", int order = 10)
        => new()
        {
            CategoryId = id,
            CategoryCode = "C" + id,
            CategoryName = name,
            ColorHex = color,
            DisplayOrder = order,
            IsActive = true,
        };
}
