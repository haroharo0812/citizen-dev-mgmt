using CitizenDevMgmt.Core.Models;

namespace CitizenDevMgmt.Core.Services;

/// <summary>
/// 月別開発状況（要件③）の集計。DBに依存しないため単体テストで検証できる。
/// 集計対象は「明細タスク」（アプリのサマリ行を除いたタスク）とする。
/// </summary>
public static class MonthlyReportBuilder
{
    /// <summary>
    /// 子タスクを持つタスク（サマリ行）の TaskId を集める。
    /// サマリ行は子タスクの合計値を持つため、そのまま数えると二重計上になる。
    /// </summary>
    public static HashSet<int> CollectSummaryTaskIds(IEnumerable<TaskItem> tasks)
        => tasks.Where(t => t.ParentTaskId.HasValue)
                .Select(t => t.ParentTaskId!.Value)
                .ToHashSet();

    /// <summary>集計対象（サマリ行ではない明細タスク）かどうか。</summary>
    public static bool IsDetailTask(TaskItem task, IReadOnlySet<int> summaryTaskIds)
        => !summaryTaskIds.Contains(task.TaskId);

    /// <summary>集計対象のタスクだけを抽出する。</summary>
    public static List<TaskItem> DetailTasks(IEnumerable<TaskItem> tasks)
    {
        var list = tasks as IList<TaskItem> ?? tasks.ToList();
        var summaryIds = CollectSummaryTaskIds(list);
        return list.Where(t => IsDetailTask(t, summaryIds)).ToList();
    }

    /// <param name="tasks">対象タスク。</param>
    /// <param name="year">集計する年。</param>
    /// <param name="releasedAppCounts">月ごとのアプリ本番リリース件数。</param>
    /// <param name="today">
    /// 基準日。これより後の月は「月末仕掛」「月末遅延」を集計しない（まだ確定しないため）。
    /// 省略時は本日。
    /// </param>
    public static List<MonthlyStatusRow> Build(IEnumerable<TaskItem> tasks, int year,
        IReadOnlyDictionary<int, int>? releasedAppCounts = null, DateTime? today = null)
    {
        var baseDate = (today ?? DateTime.Today).Date;
        var targets = DetailTasks(tasks);
        var rows = new List<MonthlyStatusRow>(12);

        for (var month = 1; month <= 12; month++)
        {
            var monthStart = new DateTime(year, month, 1);
            var monthEnd = monthStart.AddMonths(1).AddDays(-1);
            // 当月は「基準日時点」で、過去月は「月末時点」で仕掛・遅延を数える。
            // 基準日より後に始まる月は実績が存在しないため集計対象外とする。
            var isFuture = monthStart > baseDate;
            var evalDate = monthEnd <= baseDate ? monthEnd : baseDate;

            var row = new MonthlyStatusRow { Year = year, Month = month, IsFuture = isFuture };

            foreach (var task in targets)
            {
                if (InMonth(task.CreatedAt, year, month))
                {
                    row.CreatedCount++;
                }

                if (task.ActualStartDate is { } actualStart && InMonth(actualStart, year, month))
                {
                    row.StartedCount++;
                }

                if (task.ActualEndDate is { } actualEnd && InMonth(actualEnd, year, month))
                {
                    row.CompletedCount++;
                    row.ActualHours += task.ActualHours;
                }

                // 月末時点で着手済み・未完了（将来月は確定しないため集計しない）
                if (!isFuture && task.ActualStartDate is { } started && started.Date <= evalDate
                    && (task.ActualEndDate is null || task.ActualEndDate.Value.Date > evalDate)
                    && task.Kind != StatusKind.Canceled)
                {
                    row.InProgressAtEnd++;
                }

                // 月末時点で予定終了日を超過していて未完了（将来月は集計しない）
                if (!isFuture && task.PlannedEndDate is { } plannedEnd && plannedEnd.Date <= evalDate
                    && (task.ActualEndDate is null || task.ActualEndDate.Value.Date > evalDate)
                    && task.Kind != StatusKind.Canceled)
                {
                    row.DelayedAtEnd++;
                }

                row.PlannedHours += ProrateHours(task, monthStart, monthEnd);
            }

            row.PlannedHours = Math.Round(row.PlannedHours, 1);
            row.ActualHours = Math.Round(row.ActualHours, 1);

            if (releasedAppCounts is not null && releasedAppCounts.TryGetValue(month, out var released))
            {
                row.ReleasedAppCount = released;
            }

            rows.Add(row);
        }

        return rows;
    }

    /// <summary>
    /// 予定工数を予定期間の日数で按分し、その月に重なる分だけを返す。
    /// 予定期間が未設定のタスクは按分しない（0）。
    /// </summary>
    public static decimal ProrateHours(TaskItem task, DateTime monthStart, DateTime monthEnd)
    {
        if (task.PlannedStartDate is null || task.PlannedEndDate is null || task.EstimateHours <= 0)
        {
            return 0m;
        }

        var start = task.PlannedStartDate.Value.Date;
        var end = task.PlannedEndDate.Value.Date;
        var totalDays = (end - start).Days + 1;
        if (totalDays <= 0)
        {
            return 0m;
        }

        var overlapStart = start > monthStart ? start : monthStart;
        var overlapEnd = end < monthEnd ? end : monthEnd;
        var overlapDays = (overlapEnd - overlapStart).Days + 1;
        if (overlapDays <= 0)
        {
            return 0m;
        }

        return Math.Round(task.EstimateHours * overlapDays / totalDays, 2);
    }

    /// <summary>カテゴリ別×月別の件数（予定開始月で分類）。</summary>
    public static List<CategorySummaryRow> BuildCategoryMatrix(IEnumerable<TaskItem> tasks, int year,
        IEnumerable<Category> categories)
    {
        var targets = DetailTasks(tasks);
        var rows = new List<CategorySummaryRow>();

        foreach (var category in categories.OrderBy(c => c.DisplayOrder))
        {
            var row = new CategorySummaryRow
            {
                CategoryId = category.CategoryId,
                CategoryName = category.CategoryName,
                ColorHex = category.ColorHex,
            };

            foreach (var task in targets.Where(t => t.CategoryId == category.CategoryId))
            {
                row.TotalCount++;
                row.EstimateHours += task.EstimateHours;
                row.ActualHours += task.ActualHours;

                switch (task.Kind)
                {
                    case StatusKind.Done:
                        row.DoneCount++;
                        break;
                    case StatusKind.InProgress:
                        row.InProgressCount++;
                        break;
                    case StatusKind.NotStarted:
                        row.NotStartedCount++;
                        break;
                }

                if (task.DelayDays > 0)
                {
                    row.DelayedCount++;
                }

                var basis = task.PlannedStartDate ?? task.CreatedAt;
                if (basis.Year == year && basis.Month is >= 1 and <= 12)
                {
                    row.MonthlyCounts[basis.Month]++;
                }
            }

            rows.Add(row);
        }

        return rows;
    }

    private static bool InMonth(DateTime? value, int year, int month)
        => value.HasValue && value.Value.Year == year && value.Value.Month == month;
}
