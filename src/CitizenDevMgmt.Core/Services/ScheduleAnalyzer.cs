using CitizenDevMgmt.Core.Models;

namespace CitizenDevMgmt.Core.Services;

/// <summary>日程の整合性に関する指摘。</summary>
public sealed record ScheduleIssue(int TaskId, string TaskCode, string Message, ScheduleIssueLevel Level);

public enum ScheduleIssueLevel
{
    /// <summary>注意（日程は成立するが望ましくない）</summary>
    Warning,

    /// <summary>エラー（依存関係が破綻している）</summary>
    Error,
}

/// <summary>
/// 依存関係と日程の整合性を判定する（DB非依存。単体テスト対象）。
/// </summary>
public static class ScheduleAnalyzer
{
    /// <summary>
    /// 先行 → 後続 の依存を追加したときに循環が生じるかを判定する。
    /// </summary>
    public static bool WouldCreateCycle(IEnumerable<TaskDependency> existing, int predecessorTaskId, int successorTaskId)
    {
        if (predecessorTaskId == successorTaskId)
        {
            return true;
        }

        var map = new Dictionary<int, List<int>>();
        foreach (var dependency in existing)
        {
            if (!map.TryGetValue(dependency.PredecessorTaskId, out var list))
            {
                list = new List<int>();
                map[dependency.PredecessorTaskId] = list;
            }

            list.Add(dependency.SuccessorTaskId);
        }

        // 後続タスクから辿って先行タスクに戻れるなら循環になる
        var visited = new HashSet<int>();
        var stack = new Stack<int>();
        stack.Push(successorTaskId);
        while (stack.Count > 0)
        {
            var current = stack.Pop();
            if (current == predecessorTaskId)
            {
                return true;
            }

            if (!visited.Add(current) || !map.TryGetValue(current, out var next))
            {
                continue;
            }

            foreach (var id in next)
            {
                stack.Push(id);
            }
        }

        return false;
    }

    /// <summary>依存関係に対して日程が矛盾していないかを検証する。</summary>
    public static List<ScheduleIssue> FindDependencyIssues(
        IEnumerable<TaskItem> tasks, IEnumerable<TaskDependency> dependencies)
    {
        var byId = tasks.ToDictionary(t => t.TaskId);
        var issues = new List<ScheduleIssue>();

        foreach (var dependency in dependencies)
        {
            if (!byId.TryGetValue(dependency.PredecessorTaskId, out var pre)
                || !byId.TryGetValue(dependency.SuccessorTaskId, out var suc))
            {
                continue;
            }

            var lag = dependency.LagDays;
            switch (dependency.DependencyType)
            {
                case "FS":
                    if (pre.PlannedEndDate is { } preEnd && suc.PlannedStartDate is { } sucStart
                        && sucStart.Date < preEnd.Date.AddDays(lag))
                    {
                        issues.Add(new ScheduleIssue(suc.TaskId, suc.TaskCode,
                            $"「{suc.Title}」の予定開始日({sucStart:yyyy/MM/dd})が、先行タスク「{pre.Title}」の予定終了日({preEnd:yyyy/MM/dd})より前になっています。",
                            ScheduleIssueLevel.Error));
                    }

                    break;

                case "SS":
                    if (pre.PlannedStartDate is { } ps && suc.PlannedStartDate is { } ss
                        && ss.Date < ps.Date.AddDays(lag))
                    {
                        issues.Add(new ScheduleIssue(suc.TaskId, suc.TaskCode,
                            $"「{suc.Title}」の予定開始日が、先行タスク「{pre.Title}」の予定開始日より前になっています。",
                            ScheduleIssueLevel.Error));
                    }

                    break;

                case "FF":
                    if (pre.PlannedEndDate is { } pe && suc.PlannedEndDate is { } se
                        && se.Date < pe.Date.AddDays(lag))
                    {
                        issues.Add(new ScheduleIssue(suc.TaskId, suc.TaskCode,
                            $"「{suc.Title}」の予定終了日が、先行タスク「{pre.Title}」の予定終了日より前になっています。",
                            ScheduleIssueLevel.Error));
                    }

                    break;
            }

            // 先行タスクが遅れているのに後続が着手済みのケース
            if (pre.Kind != StatusKind.Done && suc.ActualStartDate is not null && dependency.DependencyType == "FS")
            {
                issues.Add(new ScheduleIssue(suc.TaskId, suc.TaskCode,
                    $"先行タスク「{pre.Title}」が未完了のまま、「{suc.Title}」が着手されています。",
                    ScheduleIssueLevel.Warning));
            }
        }

        return issues;
    }

    /// <summary>遅延日数（予定終了日を過ぎた未完了タスク）。完了・中止は0。</summary>
    public static int CalculateDelayDays(TaskItem task, DateTime today)
    {
        if (task.IsClosed || task.PlannedEndDate is null)
        {
            return 0;
        }

        var days = (today.Date - task.PlannedEndDate.Value.Date).Days;
        return days > 0 ? days : 0;
    }

    /// <summary>
    /// 進捗の健全性を判定する。経過日数の割合に対して進捗率が20ポイント以上不足していれば注意とする。
    /// </summary>
    public static ScheduleIssueLevel? EvaluateProgressHealth(TaskItem task, DateTime today, int thresholdPoints = 20)
    {
        if (task.IsClosed || task.PlannedStartDate is null || task.PlannedEndDate is null)
        {
            return null;
        }

        var start = task.PlannedStartDate.Value.Date;
        var end = task.PlannedEndDate.Value.Date;
        if (today.Date < start)
        {
            return null;
        }

        var totalDays = (end - start).Days + 1;
        var elapsedDays = Math.Min((today.Date - start).Days + 1, totalDays);
        var expected = totalDays <= 0 ? 100 : (int)Math.Round(elapsedDays * 100.0 / totalDays);
        var gap = expected - task.ProgressRate;

        if (today.Date > end && task.ProgressRate < 100)
        {
            return ScheduleIssueLevel.Error;
        }

        return gap >= thresholdPoints ? ScheduleIssueLevel.Warning : null;
    }
}
