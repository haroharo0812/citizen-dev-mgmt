using CitizenDevMgmt.Core.Models;

namespace CitizenDevMgmt.Core.Services;

/// <summary>入力チェックの結果。</summary>
public sealed class ValidationResult
{
    public List<string> Errors { get; } = new();
    public List<string> Warnings { get; } = new();

    public bool IsValid => Errors.Count == 0;
    public string ErrorText => string.Join(Environment.NewLine, Errors);
    public string WarningText => string.Join(Environment.NewLine, Warnings);
}

/// <summary>タスク登録・更新時の入力チェック（画面とサービスの双方から使用する）。</summary>
public static class TaskValidator
{
    public const int MaxTitleLength = 120;
    public const int MaxCodeLength = 20;

    /// <summary>
    /// タスクの妥当性を検証する。
    /// </summary>
    /// <param name="task">検証対象。</param>
    /// <param name="statusKind">選択されている状態の区分。</param>
    /// <param name="isParentTask">子タスクを持つ（集計される）タスクかどうか。</param>
    public static ValidationResult Validate(TaskItem task, StatusKind statusKind, bool isParentTask = false)
    {
        var result = new ValidationResult();

        if (string.IsNullOrWhiteSpace(task.TaskCode))
        {
            result.Errors.Add("タスクコードを入力してください。");
        }
        else if (task.TaskCode.Length > MaxCodeLength)
        {
            result.Errors.Add($"タスクコードは{MaxCodeLength}文字以内で入力してください。");
        }

        if (string.IsNullOrWhiteSpace(task.Title))
        {
            result.Errors.Add("件名を入力してください。");
        }
        else if (task.Title.Length > MaxTitleLength)
        {
            result.Errors.Add($"件名は{MaxTitleLength}文字以内で入力してください。");
        }

        if (task.CategoryId <= 0)
        {
            result.Errors.Add("目的別カテゴリを選択してください。");
        }

        if (task.StatusId <= 0)
        {
            result.Errors.Add("状態を選択してください。");
        }

        if (task.Priority is < 1 or > 3)
        {
            result.Errors.Add("優先度の値が不正です。");
        }

        if (task.ProgressRate is < 0 or > 100)
        {
            result.Errors.Add("進捗率は0～100の範囲で入力してください。");
        }

        if (task.EstimateHours < 0 || task.ActualHours < 0)
        {
            result.Errors.Add("工数に負の値は入力できません。");
        }

        if (!isParentTask)
        {
            if (task.PlannedStartDate is null)
            {
                result.Errors.Add("予定開始日を入力してください。");
            }

            if (task.PlannedEndDate is null)
            {
                result.Errors.Add("予定終了日を入力してください。");
            }
        }

        if (task.PlannedStartDate is { } ps && task.PlannedEndDate is { } pe && ps.Date > pe.Date)
        {
            result.Errors.Add("予定終了日は予定開始日以降の日付を入力してください。");
        }

        if (task.ActualStartDate is { } asd && task.ActualEndDate is { } aed && asd.Date > aed.Date)
        {
            result.Errors.Add("実績終了日は実績開始日以降の日付を入力してください。");
        }

        if (task.IsMilestone && task.PlannedStartDate is { } ms && task.PlannedEndDate is { } me && ms.Date != me.Date)
        {
            result.Errors.Add("マイルストーンは予定開始日と予定終了日を同じ日付にしてください。");
        }

        if (task.ParentTaskId.HasValue && task.ParentTaskId.Value == task.TaskId && task.TaskId != 0)
        {
            result.Errors.Add("自分自身を親タスクに指定することはできません。");
        }

        switch (statusKind)
        {
            case StatusKind.Done:
                if (task.ActualEndDate is null)
                {
                    result.Errors.Add("完了状態のタスクには実績終了日が必要です。");
                }

                if (task.ActualStartDate is null)
                {
                    result.Warnings.Add("実績開始日が未入力です。完了タスクは実績開始日も記録することを推奨します。");
                }

                if (task.ProgressRate != 100)
                {
                    result.Warnings.Add("完了状態のため、進捗率を100%として保存します。");
                }

                break;

            case StatusKind.InProgress:
                if (task.ActualStartDate is null)
                {
                    result.Warnings.Add("実績開始日が未入力です。着手日を入力すると月別の着手件数に反映されます。");
                }

                if (task.ProgressRate == 0)
                {
                    result.Warnings.Add("進行中のタスクの進捗率が0%です。");
                }

                if (task.ActualEndDate is not null)
                {
                    result.Warnings.Add("実績終了日が入力されていますが、状態が完了ではありません。");
                }

                break;

            case StatusKind.NotStarted:
                if (task.ProgressRate > 0)
                {
                    result.Warnings.Add("未着手のタスクに進捗率が入力されています。");
                }

                if (task.ActualStartDate is not null)
                {
                    result.Warnings.Add("未着手のタスクに実績開始日が入力されています。");
                }

                break;
        }

        if (task.EstimateHours > 0 && task.ActualHours > task.EstimateHours * 1.5m)
        {
            result.Warnings.Add($"実績工数が予定工数の1.5倍（{task.EstimateHours * 1.5m:0.0}h）を超えています。");
        }

        return result;
    }

    /// <summary>完了状態のとき進捗率を100%に補正するなど、保存前の値の整合を取る。</summary>
    public static void Normalize(TaskItem task, StatusKind statusKind, DateTime today)
    {
        task.Title = (task.Title ?? string.Empty).Trim();
        task.TaskCode = (task.TaskCode ?? string.Empty).Trim();

        switch (statusKind)
        {
            case StatusKind.Done:
                task.ProgressRate = 100;
                task.ActualEndDate ??= today.Date;
                task.ActualStartDate ??= task.PlannedStartDate ?? task.ActualEndDate;
                break;

            case StatusKind.NotStarted:
                task.ProgressRate = 0;
                task.ActualStartDate = null;
                task.ActualEndDate = null;
                break;

            case StatusKind.InProgress:
                task.ActualEndDate = null;
                if (task.ProgressRate >= 100)
                {
                    task.ProgressRate = 99;
                }

                break;
        }

        if (task.IsMilestone && task.PlannedStartDate is { } start)
        {
            task.PlannedEndDate = start;
        }
    }
}
