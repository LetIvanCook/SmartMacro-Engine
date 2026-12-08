namespace SmartMacro.Api.Services;

/// <summary>
/// Quy tắc ngày chung cho nhật ký nước và check-in (F2, ADR 0005):
/// không trước 2020-01-01 (cùng mốc với MealLogService.MinLogDate) và không sau hôm nay theo giờ Việt Nam.
/// Đây là lựa chọn thiết kế.
/// </summary>
public static class DailyLogDateRules
{
    public static readonly DateOnly MinDate = new(2020, 1, 1);

    public static void Validate(DateOnly date, DateOnly today)
    {
        if (date < MinDate)
            throw new ArgumentException($"Ngày không được nhỏ hơn {MinDate:yyyy-MM-dd}.");

        if (date > today)
            throw new ArgumentException($"Ngày không được ở tương lai (hôm nay là {today:yyyy-MM-dd}).");
    }
}
