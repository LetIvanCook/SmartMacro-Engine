namespace SmartMacro.Api.DTOs;

/// <summary>
/// Body của PUT /api/body-metrics/{date}. Ghi đè toàn bộ số đo của ngày đó:
/// HeightCm = null thì chiều cao của ngày đó được ghi null.
/// </summary>
public class BodyMetricUpsertRequestDto
{
    /// <summary>Cân nặng (kg). Phải &gt; 20 và &lt;= 300.</summary>
    public decimal WeightKg { get; set; }

    /// <summary>Chiều cao (cm), không bắt buộc. Nếu có thì trong [100, 250].</summary>
    public decimal? HeightCm { get; set; }
}

/// <summary>Một bản ghi số đo cơ thể của người dùng hiện tại.</summary>
public class BodyMetricResponseDto
{
    public DateOnly RecordedDate { get; set; }
    public decimal WeightKg { get; set; }
    public decimal? HeightCm { get; set; }
}
