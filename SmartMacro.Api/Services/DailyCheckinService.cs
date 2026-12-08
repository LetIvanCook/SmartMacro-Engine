using Microsoft.EntityFrameworkCore;
using SmartMacro.Api.DTOs;
using SmartMacro.Api.Interfaces;
using SmartMacro.Api.Models;

namespace SmartMacro.Api.Services;

/// <summary>
/// Bước chân và giờ ngủ nhập tay (F2, ADR 0005), một dòng mỗi người mỗi ngày trong daily_checkins.
/// Giờ ngủ được tính cho ngày thức dậy: đêm 7→8 ghi vào ngày 8.
/// </summary>
public class DailyCheckinService : IDailyCheckinService
{
    // Khoảng hợp lệ: lựa chọn thiết kế (ADR 0005), không phải ngưỡng y khoa.
    public const int MinSteps = 0;
    public const int MaxSteps = 100_000;
    public const int MinSleepMinutes = 0;
    public const int MaxSleepMinutes = 1440;

    private readonly SmartMacroDbContext _db;
    private readonly IAppClock _clock;

    public DailyCheckinService(SmartMacroDbContext db, IAppClock clock)
    {
        _db = db;
        _clock = clock;
    }

    /// <inheritdoc />
    public async Task<DailyCheckinResponseDto> GetAsync(long userId, DateOnly? date)
    {
        var targetDate = date ?? _clock.Today;
        DailyLogDateRules.Validate(targetDate, _clock.Today);

        var entity = await _db.DailyCheckins
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.UserId == userId && c.CheckinDate == targetDate);

        return new DailyCheckinResponseDto
        {
            Date = targetDate,
            Steps = entity?.Steps,
            SleepMinutes = entity?.SleepMinutes
        };
    }

    /// <inheritdoc />
    public async Task<DailyCheckinResponseDto> UpsertAsync(long userId, DateOnly date, DailyCheckinUpsertRequestDto request)
    {
        DailyLogDateRules.Validate(date, _clock.Today);

        if (request.Steps is not null && (request.Steps < MinSteps || request.Steps > MaxSteps))
            throw new ArgumentException($"Số bước chân phải từ {MinSteps} đến {MaxSteps}.");

        if (request.SleepMinutes is not null && (request.SleepMinutes < MinSleepMinutes || request.SleepMinutes > MaxSleepMinutes))
            throw new ArgumentException($"Thời gian ngủ phải từ {MinSleepMinutes} đến {MaxSleepMinutes} phút.");

        var entity = await _db.DailyCheckins
            .FirstOrDefaultAsync(c => c.UserId == userId && c.CheckinDate == date);

        var now = _clock.UtcNow;

        if (entity is null)
        {
            // Cả hai trường null và chưa có dòng nào: không có gì để lưu, không tạo dòng rỗng.
            if (request.Steps is null && request.SleepMinutes is null)
                return new DailyCheckinResponseDto { Date = date };

            entity = new DailyCheckin
            {
                UserId = userId,
                CheckinDate = date,
                CreatedAt = now
            };
            _db.DailyCheckins.Add(entity);
        }

        // Ghi đè cả hai trường; null nghĩa là xóa giá trị đó (ADR 0005).
        entity.Steps = request.Steps;
        entity.SleepMinutes = request.SleepMinutes;
        entity.UpdatedAt = now;

        await _db.SaveChangesAsync();

        return new DailyCheckinResponseDto
        {
            Date = entity.CheckinDate,
            Steps = entity.Steps,
            SleepMinutes = entity.SleepMinutes
        };
    }
}
