using System.Text;
using CitizenDevMgmt.Core.Models;

namespace CitizenDevMgmt.Core.Services;

/// <summary>一覧のCSV出力（Excelで開けるよう UTF-8 BOM 付きで書き出す）。</summary>
public static class CsvExporter
{
    public static string BuildCsv<T>(IEnumerable<T> rows, IReadOnlyList<(string Header, Func<T, object?> Value)> columns)
    {
        var builder = new StringBuilder();
        builder.AppendLine(string.Join(",", columns.Select(c => Escape(c.Header))));

        foreach (var row in rows)
        {
            builder.AppendLine(string.Join(",", columns.Select(c => Escape(Format(c.Value(row))))));
        }

        return builder.ToString();
    }

    public static void WriteFile(string path, string csv)
        => File.WriteAllText(path, csv, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

    public static string Escape(string? value)
    {
        value ??= string.Empty;
        var needsQuote = value.Contains(',') || value.Contains('"') || value.Contains('\n') || value.Contains('\r');
        value = value.Replace("\"", "\"\"");
        return needsQuote ? $"\"{value}\"" : value;
    }

    private static string Format(object? value) => value switch
    {
        null => string.Empty,
        DateTime date => date.ToString("yyyy/MM/dd"),
        decimal number => number.ToString("0.##"),
        bool flag => flag ? "○" : string.Empty,
        _ => value.ToString() ?? string.Empty,
    };

    /// <summary>タスク一覧の標準的な出力項目。</summary>
    public static IReadOnlyList<(string Header, Func<TaskItem, object?> Value)> TaskColumns { get; } = new List<(string, Func<TaskItem, object?>)>
    {
        ("タスクコード", t => t.TaskCode),
        ("件名", t => t.Title),
        ("対象アプリ", t => string.IsNullOrEmpty(t.AppCode) ? "（アプリ横断）" : $"{t.AppCode} {t.AppName}"),
        ("親タスク", t => t.ParentTitle),
        ("目的別カテゴリ", t => t.CategoryName),
        ("状態", t => t.StatusName),
        ("優先度", t => t.PriorityName),
        ("担当者", t => t.AssigneeName),
        ("依頼者", t => t.RequesterName),
        ("部署", t => t.DepartmentName),
        ("予定開始日", t => t.PlannedStartDate),
        ("予定終了日", t => t.PlannedEndDate),
        ("実績開始日", t => t.ActualStartDate),
        ("実績終了日", t => t.ActualEndDate),
        ("進捗率(%)", t => t.ProgressRate),
        ("予定工数(h)", t => t.EstimateHours),
        ("実績工数(h)", t => t.ActualHours),
        ("遅延日数", t => t.DelayDays),
        ("マイルストーン", t => t.IsMilestone),
        ("チャット件数", t => t.CommentCount),
    };

    /// <summary>月別開発状況の出力項目。</summary>
    public static IReadOnlyList<(string Header, Func<MonthlyStatusRow, object?> Value)> MonthlyColumns { get; } = new List<(string, Func<MonthlyStatusRow, object?>)>
    {
        ("年月", m => m.YearMonthLabel),
        ("起票件数", m => m.CreatedCount),
        ("着手件数", m => m.StartedCount),
        ("完了件数", m => m.CompletedCount),
        ("月末仕掛", m => m.InProgressAtEnd),
        ("月末遅延", m => m.DelayedAtEnd),
        ("予定工数(h)", m => m.PlannedHours),
        ("実績工数(h)", m => m.ActualHours),
        ("リリースアプリ数", m => m.ReleasedAppCount),
        ("完了率(%)", m => m.CompletionRatio),
    };

    /// <summary>アプリ台帳の出力項目。</summary>
    public static IReadOnlyList<(string Header, Func<AppItem, object?> Value)> AppColumns { get; } = new List<(string, Func<AppItem, object?>)>
    {
        ("アプリコード", a => a.AppCode),
        ("アプリ名", a => a.AppName),
        ("所管部署", a => a.DepartmentName),
        ("業務オーナー", a => a.OwnerName),
        ("開発担当", a => a.DeveloperName),
        ("プラットフォーム", a => a.PlatformName),
        ("目的別カテゴリ", a => a.CategoryName),
        ("稼働状態", a => a.LifecycleName),
        ("リスク", a => a.RiskName),
        ("利用者数", a => a.UserCount),
        ("リリース日", a => a.ReleasedOn),
        ("次回棚卸日", a => a.NextReviewOn),
        ("タスク数", a => a.TaskCount),
        ("完了タスク数", a => a.DoneTaskCount),
        ("予定工数(h)", a => a.EstimateHours),
        ("実績工数(h)", a => a.ActualHours),
    };
}
