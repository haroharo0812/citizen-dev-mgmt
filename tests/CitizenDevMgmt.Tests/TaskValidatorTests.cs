using CitizenDevMgmt.Core.Models;
using CitizenDevMgmt.Core.Services;

namespace CitizenDevMgmt.Tests;

public class TaskValidatorTests
{
    private static TaskItem ValidTask() => TestData.Task(
        plannedStart: new DateTime(2026, 9, 1),
        plannedEnd: new DateTime(2026, 9, 30),
        actualStart: new DateTime(2026, 9, 2));

    [Fact]
    public void 妥当なタスクはエラーにならない()
    {
        var result = TaskValidator.Validate(ValidTask(), StatusKind.InProgress);

        Assert.True(result.IsValid);
        Assert.Empty(result.Errors);
    }

    [Fact]
    public void 件名が未入力ならエラー()
    {
        var task = ValidTask();
        task.Title = "   ";

        var result = TaskValidator.Validate(task, StatusKind.InProgress);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("件名"));
    }

    [Fact]
    public void タスクコードが未入力ならエラー()
    {
        var task = ValidTask();
        task.TaskCode = string.Empty;

        var result = TaskValidator.Validate(task, StatusKind.InProgress);

        Assert.Contains(result.Errors, e => e.Contains("タスクコード"));
    }

    [Fact]
    public void カテゴリ未選択はエラー()
    {
        var task = ValidTask();
        task.CategoryId = 0;

        var result = TaskValidator.Validate(task, StatusKind.InProgress);

        Assert.Contains(result.Errors, e => e.Contains("目的別カテゴリ"));
    }

    [Fact]
    public void 予定終了日が開始日より前ならエラー()
    {
        var task = ValidTask();
        task.PlannedStartDate = new DateTime(2026, 9, 20);
        task.PlannedEndDate = new DateTime(2026, 9, 10);

        var result = TaskValidator.Validate(task, StatusKind.InProgress);

        Assert.Contains(result.Errors, e => e.Contains("予定終了日"));
    }

    [Fact]
    public void 実績終了日が実績開始日より前ならエラー()
    {
        var task = ValidTask();
        task.ActualStartDate = new DateTime(2026, 9, 20);
        task.ActualEndDate = new DateTime(2026, 9, 10);

        var result = TaskValidator.Validate(task, StatusKind.Done);

        Assert.Contains(result.Errors, e => e.Contains("実績終了日"));
    }

    [Fact]
    public void 完了状態で実績終了日が無ければエラー()
    {
        var task = ValidTask();
        task.ActualEndDate = null;

        var result = TaskValidator.Validate(task, StatusKind.Done);

        Assert.Contains(result.Errors, e => e.Contains("実績終了日が必要"));
    }

    [Fact]
    public void 予定日が未入力の明細タスクはエラー()
    {
        var task = ValidTask();
        task.PlannedStartDate = null;
        task.PlannedEndDate = null;

        var result = TaskValidator.Validate(task, StatusKind.NotStarted);

        Assert.Equal(2, result.Errors.Count);
    }

    [Fact]
    public void 親タスクは予定日が未入力でもエラーにならない()
    {
        var task = ValidTask();
        task.PlannedStartDate = null;
        task.PlannedEndDate = null;

        var result = TaskValidator.Validate(task, StatusKind.NotStarted, isParentTask: true);

        Assert.DoesNotContain(result.Errors, e => e.Contains("予定開始日"));
    }

    [Fact]
    public void 進捗率が範囲外ならエラー()
    {
        var task = ValidTask();
        task.ProgressRate = 120;

        var result = TaskValidator.Validate(task, StatusKind.InProgress);

        Assert.Contains(result.Errors, e => e.Contains("進捗率"));
    }

    [Fact]
    public void マイルストーンは開始日と終了日が同じでなければエラー()
    {
        var task = ValidTask();
        task.IsMilestone = true;

        var result = TaskValidator.Validate(task, StatusKind.InProgress);

        Assert.Contains(result.Errors, e => e.Contains("マイルストーン"));
    }

    [Fact]
    public void 未着手なのに進捗が入っていれば警告()
    {
        var task = ValidTask();
        task.ProgressRate = 40;
        task.ActualStartDate = null;

        var result = TaskValidator.Validate(task, StatusKind.NotStarted);

        Assert.True(result.IsValid);
        Assert.Contains(result.Warnings, w => w.Contains("進捗率"));
    }

    [Fact]
    public void 実績工数が予定の1_5倍を超えると警告()
    {
        var task = ValidTask();
        task.EstimateHours = 10m;
        task.ActualHours = 16m;

        var result = TaskValidator.Validate(task, StatusKind.InProgress);

        Assert.Contains(result.Warnings, w => w.Contains("実績工数"));
    }

    [Fact]
    public void 完了へ変更すると進捗100と実績日が補完される()
    {
        var task = ValidTask();
        task.ProgressRate = 60;
        task.ActualEndDate = null;

        TaskValidator.Normalize(task, StatusKind.Done, TestData.Today);

        Assert.Equal(100, task.ProgressRate);
        Assert.Equal(TestData.Today, task.ActualEndDate);
        Assert.NotNull(task.ActualStartDate);
    }

    [Fact]
    public void 未着手へ変更すると進捗と実績日が消える()
    {
        var task = ValidTask();
        task.ProgressRate = 80;
        task.ActualEndDate = new DateTime(2026, 9, 15);

        TaskValidator.Normalize(task, StatusKind.NotStarted, TestData.Today);

        Assert.Equal(0, task.ProgressRate);
        Assert.Null(task.ActualStartDate);
        Assert.Null(task.ActualEndDate);
    }

    [Fact]
    public void 進行中は進捗100にならず実績終了日も消える()
    {
        var task = ValidTask();
        task.ProgressRate = 100;
        task.ActualEndDate = new DateTime(2026, 9, 15);

        TaskValidator.Normalize(task, StatusKind.InProgress, TestData.Today);

        Assert.Equal(99, task.ProgressRate);
        Assert.Null(task.ActualEndDate);
    }

    [Fact]
    public void マイルストーンは正規化で終了日が開始日に揃う()
    {
        var task = ValidTask();
        task.IsMilestone = true;

        TaskValidator.Normalize(task, StatusKind.InProgress, TestData.Today);

        Assert.Equal(task.PlannedStartDate, task.PlannedEndDate);
    }
}
