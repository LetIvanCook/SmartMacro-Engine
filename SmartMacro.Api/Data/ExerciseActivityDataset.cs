using System.Text.Json;

namespace SmartMacro.Api.Data;

/// <summary>Bộ dữ liệu hoạt động thể lực kèm MET, dùng cho gợi ý bài tập (S3).</summary>
public sealed record ExerciseActivityDataset(
    string Source,
    string Citation,
    string VerificationNote,
    IReadOnlyList<ExerciseActivity> Activities);

/// <summary>Một hoạt động trong 2024 Adult Compendium.</summary>
/// <param name="CompendiumCode">Mã 5 chữ số trong Compendium (2 chữ số đầu là nhóm lớn). Lưu dạng chuỗi để giữ số 0 đầu.</param>
/// <param name="DescriptionEn">Mô tả gốc tiếng Anh, giữ nguyên văn để truy vết.</param>
/// <param name="NameVi">Bản dịch mô tả sang tiếng Việt để hiển thị.</param>
/// <param name="Met">MET theo Compendium (gộp, gồm cả 1 MET lúc nghỉ). Không được sửa.</param>
/// <param name="Category">Nhóm do dự án gán: aerobic hoặc strength (xem <see cref="ExerciseCategories"/>).</param>
public sealed record ExerciseActivity(
    string CompendiumCode,
    string DescriptionEn,
    string NameVi,
    decimal Met,
    string Category,
    string SourceRef);

/// <summary>Nhóm hoạt động dùng trong luật gợi ý.</summary>
public static class ExerciseCategories
{
    /// <summary>Hoạt động aerobic: dùng để bù năng lượng dư (R2).</summary>
    public const string Aerobic = "aerobic";

    /// <summary>Tập tăng sức mạnh cơ: gợi ý cho mục tiêu bulking (R6), không tính kcal.</summary>
    public const string Strength = "strength";
}

/// <summary>
/// Dữ liệu MET từ 2024 Adult Compendium of Physical Activities:
/// Herrmann SD, Willis EA, Ainsworth BE, Barreira TV, Hastert M, Kracht CL, Schuna Jr. JM, Cai Z, Quan M,
/// Tudor-Locke C, Whitt-Glover MC, Jacobs DR. 2024 Adult Compendium of Physical Activities: A third update of
/// the energy costs of human activities. J Sport Health Sci. 2024;13(1):6-12. doi:10.1016/j.jshs.2023.10.010.
/// Website: https://pacompendium.com/ (chủ dự án đối chiếu từng dòng và gửi ngày 2026-12-07).
/// Bài báo theo giấy phép CC BY-NC-ND 4.0; website ghi Adult Compendium "free to use for commercial purposes"
/// và yêu cầu không sửa MET, không gộp hoạt động khác MET. Áp dụng cho người 19–59 tuổi.
/// File JSON nhúng vào assembly (EmbeddedResource), nên luôn có trong gói publish.
/// Xem docs/decisions/0002-workout-suggestions.md.
/// </summary>
public static class Compendium2024Data
{
    public const string Source = "compendium_2024_adult";
    public const string ResourceName = "SmartMacro.Api.Data.Seed.compendium_2024_adult_activities.json";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>Mở luồng đọc tài nguyên nhúng; ném lỗi nếu tài nguyên không có trong assembly.</summary>
    public static Stream OpenResource()
        => typeof(Compendium2024Data).Assembly.GetManifestResourceStream(ResourceName)
           ?? throw new InvalidOperationException($"Không tìm thấy tài nguyên nhúng '{ResourceName}'.");

    public static ExerciseActivityDataset Load()
    {
        using var stream = OpenResource();
        var dataset = JsonSerializer.Deserialize<ExerciseActivityDataset>(stream, JsonOptions)
                      ?? throw new InvalidOperationException($"Tài nguyên '{ResourceName}' rỗng.");

        if (dataset.Source != Source || dataset.Activities is null)
        {
            throw new InvalidOperationException($"Tài nguyên '{ResourceName}' không đúng định dạng.");
        }

        return dataset;
    }
}
