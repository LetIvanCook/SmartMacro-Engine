using System;
using System.Collections.Generic;

namespace SmartMacro.Api.Models;

/// <summary>
/// Một bài tập do người dùng tự ghi (F3, ADR 0006): Cardio hoặc Strength.
/// Bảng exercise_logs, migration AddExerciseLogs. Chỉ để ghi lại và hiển thị,
/// không đưa vào mục tiêu năng lượng hay gợi ý tập luyện.
/// </summary>
public partial class ExerciseLog
{
    public long ExerciseLogId { get; set; }

    public long UserId { get; set; }

    /// <summary>Ngày nghiệp vụ theo giờ Việt Nam (IAppClock.Today).</summary>
    public DateOnly LogDate { get; set; }

    /// <summary>"cardio" hoặc "strength" (xem <see cref="ExerciseTypes"/>).</summary>
    public string ExerciseType { get; set; } = null!;

    /// <summary>Mã 2024 Adult Compendium. Cardio: bắt buộc. Strength: chỉ có khi người dùng chọn để ước tính kcal.</summary>
    public string? CompendiumCode { get; set; }

    /// <summary>Cardio: snapshot tên tiếng Việt của hoạt động. Strength: tên bài người dùng nhập.</summary>
    public string ExerciseName { get; set; } = null!;

    public int? DurationMinutes { get; set; }

    /// <summary>Snapshot MET lúc ghi (null khi không có mã Compendium).</summary>
    public decimal? Met { get; set; }

    /// <summary>Snapshot cân nặng cơ thể đã dùng để tính kcal (null khi không tính).</summary>
    public decimal? BodyWeightKg { get; set; }

    /// <summary>Snapshot kcal ước tính lúc ghi; không tính lại. Null khi không ước tính được.</summary>
    public decimal? EstimatedKcal { get; set; }

    /// <summary>Thời điểm ghi, UTC.</summary>
    public DateTime CreatedAt { get; set; }

    public virtual ICollection<ExerciseSet> Sets { get; set; } = new List<ExerciseSet>();
}

/// <summary>Hai loại bài tập của nhật ký F3.</summary>
public static class ExerciseTypes
{
    public const string Cardio = "cardio";
    public const string Strength = "strength";
}
