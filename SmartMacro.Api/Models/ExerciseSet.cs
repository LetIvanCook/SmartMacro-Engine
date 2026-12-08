namespace SmartMacro.Api.Models;

/// <summary>Một set của bài Strength (F3, ADR 0006). Bảng exercise_sets, migration AddExerciseLogs.</summary>
public partial class ExerciseSet
{
    public long ExerciseSetId { get; set; }

    public long ExerciseLogId { get; set; }

    /// <summary>Thứ tự set trong bài, bắt đầu từ 1.</summary>
    public short SetNumber { get; set; }

    public short Reps { get; set; }

    /// <summary>Mức tạ (kg). 0 với bài bodyweight.</summary>
    public decimal WeightKg { get; set; }

    public virtual ExerciseLog ExerciseLog { get; set; } = null!;
}
