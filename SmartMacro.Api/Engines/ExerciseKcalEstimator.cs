namespace SmartMacro.Api.Engines;

/// <summary>
/// Ước tính kcal của một bài tập đã ghi (F3, ADR 0006). Hàm thuần, không phụ thuộc EF Core hay đồng hồ.
/// Chỉ dùng để hiển thị: không đưa vào mục tiêu năng lượng hay gợi ý tập luyện (S3).
/// </summary>
public static class ExerciseKcalEstimator
{
    /// <summary>
    /// kcal = (MET − 1) × cân nặng (kg) × số phút / 60, làm tròn 2 chữ số (MidpointRounding.AwayFromZero).
    /// Cùng công thức "MET thuần" của ADR 0002: trừ 1 MET vì BMR × PAL đã gồm năng lượng lúc nghỉ.
    /// Đây là suy luận thiết kế từ định nghĩa MET (1 MET ≈ 1 kcal/kg/giờ), không phải công thức trích từ nguồn.
    /// MET lấy từ 2024 Adult Compendium of Physical Activities (Herrmann và cộng sự, J Sport Health Sci. 2024;13(1):6-12).
    /// </summary>
    public static decimal Estimate(decimal met, decimal bodyWeightKg, int durationMinutes)
    {
        // Nhân trước, chia 60 sau cùng để tránh sai số do số thập phân vô hạn.
        var kcal = (met - 1m) * bodyWeightKg * durationMinutes / 60m;
        return Math.Round(kcal, 2, MidpointRounding.AwayFromZero);
    }
}
