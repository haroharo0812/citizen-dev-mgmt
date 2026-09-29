namespace CitizenDevMgmt.Core.Models;

/// <summary>月別開発状況の1か月分（要件③）。</summary>
public sealed class MonthlyStatusRow
{
    public int Year { get; set; }
    public int Month { get; set; }

    /// <summary>その月に起票されたタスク数。</summary>
    public int CreatedCount { get; set; }
    /// <summary>その月に着手されたタスク数（実績開始日ベース）。</summary>
    public int StartedCount { get; set; }
    /// <summary>その月に完了したタスク数（実績終了日ベース）。</summary>
    public int CompletedCount { get; set; }
    /// <summary>月末時点（当月は基準日時点）で進行中（着手済み・未完了）のタスク数。</summary>
    public int InProgressAtEnd { get; set; }
    /// <summary>月末時点（当月は基準日時点）で予定終了日を過ぎている未完了タスク数。</summary>
    public int DelayedAtEnd { get; set; }
    /// <summary>その月に予定期間が重なるタスクの予定工数（日数按分）。</summary>
    public decimal PlannedHours { get; set; }
    /// <summary>その月に完了したタスクの実績工数。</summary>
    public decimal ActualHours { get; set; }
    /// <summary>その月に本番リリースされたアプリ数。</summary>
    public int ReleasedAppCount { get; set; }

    /// <summary>基準日より後に始まる月（実績がまだ無い月）かどうか。</summary>
    public bool IsFuture { get; set; }

    public DateTime FirstDay => new(Year, Month, 1);
    public DateTime LastDay => new(Year, Month, DateTime.DaysInMonth(Year, Month));
    public string YearMonthLabel => $"{Year}年{Month}月";
    public string ShortLabel => $"{Month}月";

    /// <summary>完了 ÷ 起票。起票が0なら0。</summary>
    public decimal CompletionRatio => CreatedCount == 0 ? 0m : Math.Round((decimal)CompletedCount / CreatedCount * 100m, 1);
}

/// <summary>カテゴリ別の集計行（月別画面・ダッシュボードで使用）。</summary>
public sealed class CategorySummaryRow
{
    public int CategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public string ColorHex { get; set; } = "#4A7EBB";
    public int TotalCount { get; set; }
    public int DoneCount { get; set; }
    public int InProgressCount { get; set; }
    public int NotStartedCount { get; set; }
    public int DelayedCount { get; set; }
    public decimal EstimateHours { get; set; }
    public decimal ActualHours { get; set; }
    /// <summary>月ごとの件数（indexは 1..12）。</summary>
    public int[] MonthlyCounts { get; } = new int[13];

    public decimal DoneRatio => TotalCount == 0 ? 0m : Math.Round((decimal)DoneCount / TotalCount * 100m, 1);
}

/// <summary>ダッシュボードの概況値。</summary>
public sealed class DashboardSummary
{
    public int TotalTaskCount { get; set; }
    public int NotStartedCount { get; set; }
    public int InProgressCount { get; set; }
    public int DoneCount { get; set; }
    public int SuspendedCount { get; set; }
    public int CanceledCount { get; set; }
    public int DelayedCount { get; set; }
    public int DueWithin7DaysCount { get; set; }
    public int CompletedThisMonthCount { get; set; }
    public int CreatedThisMonthCount { get; set; }
    public int MyTaskCount { get; set; }
    public int MyUnreadCommentCount { get; set; }

    public int AppTotalCount { get; set; }
    public int AppInProductionCount { get; set; }
    public int AppHighRiskCount { get; set; }
    public int AppReviewOverdueCount { get; set; }

    public decimal TotalEstimateHours { get; set; }
    public decimal TotalActualHours { get; set; }

    public decimal DoneRatio => TotalTaskCount == 0 ? 0m : Math.Round((decimal)DoneCount / TotalTaskCount * 100m, 1);
}

/// <summary>アプリの稼働状態別件数。</summary>
public sealed class LifecycleCountRow
{
    public string LifecycleStatus { get; set; } = string.Empty;
    public string LifecycleName => EnumMap.ToLifecycleName(LifecycleStatus);
    public int Count { get; set; }
}
