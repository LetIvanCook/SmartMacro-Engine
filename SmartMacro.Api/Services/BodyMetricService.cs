using Microsoft.EntityFrameworkCore;
using SmartMacro.Api.DTOs;
using SmartMacro.Api.Exceptions;
using SmartMacro.Api.Interfaces;
using SmartMacro.Api.Models;

namespace SmartMacro.Api.Services;

/// <summary>
/// Đọc/ghi số đo cơ thể trong bảng user_body_metrics có sẵn (không đổi schema).
/// Mọi truy vấn đều lọc theo userId lấy từ JWT. Không lưu BmrKcal: BMR được tính khi đọc.
/// </summary>
public class BodyMetricService : IBodyMetricService
{
    // Khoảng giá trị hợp lệ: lựa chọn thiết kế (S3-01 bước 0, mục 7), không phải ngưỡng y khoa.
    public const decimal MinWeightKgExclusive = 20m;
    public const decimal MaxWeightKg = 300m;
    public const decimal MinHeightCm = 100m;
    public const decimal MaxHeightCm = 250m;

    private readonly SmartMacroDbContext _db;
    private readonly IAppClock _clock;

    public BodyMetricService(SmartMacroDbContext db, IAppClock clock)
    {
        _db = db;
        _clock = clock;
    }

    /// <inheritdoc />
    public async Task<BodyMetricResponseDto> GetLatestAsync(long userId)
    {
        var today = _clock.Today;

        var latest = await _db.UserBodyMetrics
            .AsNoTracking()
            .Where(m => m.UserId == userId && m.RecordedDate <= today)
            .OrderByDescending(m => m.RecordedDate)
            .FirstOrDefaultAsync();

        if (latest is null)
            throw new NotFoundException("Chưa có số đo cơ thể nào. Hãy nhập cân nặng (và chiều cao) trước.");

        return ToDto(latest);
    }

    /// <inheritdoc />
    public async Task<BodyMetricResponseDto> UpsertAsync(long userId, DateOnly date, BodyMetricUpsertRequestDto request)
    {
        if (date > _clock.Today)
            throw new ArgumentException("Ngày ghi số đo không được ở tương lai.");

        // Cột decimal(5,2): làm tròn trước rồi mới kiểm tra, để giá trị được lưu luôn thỏa khoảng hợp lệ.
        var weightKg = Round2(request.WeightKg);
        var heightCm = request.HeightCm is null ? (decimal?)null : Round2(request.HeightCm.Value);

        if (weightKg <= MinWeightKgExclusive || weightKg > MaxWeightKg)
            throw new ArgumentException($"Cân nặng phải lớn hơn {MinWeightKgExclusive} kg và không quá {MaxWeightKg} kg.");

        if (heightCm is not null && (heightCm < MinHeightCm || heightCm > MaxHeightCm))
            throw new ArgumentException($"Chiều cao phải trong khoảng {MinHeightCm}–{MaxHeightCm} cm.");

        var entity = await _db.UserBodyMetrics
            .FirstOrDefaultAsync(m => m.UserId == userId && m.RecordedDate == date);

        if (entity is null)
        {
            entity = new UserBodyMetric
            {
                UserId = userId,
                RecordedDate = date,
                CreatedAt = _clock.UtcNow
            };
            _db.UserBodyMetrics.Add(entity);
        }

        entity.WeightKg = weightKg;
        entity.HeightCm = heightCm;

        await _db.SaveChangesAsync();

        return ToDto(entity);
    }

    private static BodyMetricResponseDto ToDto(UserBodyMetric entity) => new()
    {
        RecordedDate = entity.RecordedDate,
        WeightKg = entity.WeightKg,
        HeightCm = entity.HeightCm
    };

    private static decimal Round2(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
