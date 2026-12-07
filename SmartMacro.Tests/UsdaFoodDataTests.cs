using System.Text.Json;
using FluentAssertions;
using SmartMacro.Api.Data;

namespace SmartMacro.Tests;

/// <summary>
/// Kiểm tra file dữ liệu seed USDA nhúng trong assembly (S2-02). Đọc trực tiếp tài nguyên nhúng,
/// không phụ thuộc file cấu hình, đường dẫn tương đối hay file xuất nằm ngoài repo.
/// </summary>
public class UsdaFoodDataTests
{
    private const decimal Decimal62Max = 9999.99m;
    private const decimal EnergyTolerance = 0.10m;

    // 21 mục lệch quá 10% so với 4P+4G+9L, đã được chủ dự án chốt miễn kiểm tra (S2-02).
    private static readonly int[] EnergyExemptCodes =
        [3, 4, 5, 12, 16, 19, 30, 32, 33, 36, 38, 39, 53, 55, 59, 85, 86, 90, 93, 104, 105];

    private static readonly ReferenceFoodDataset Dataset = UsdaFoodsData.Load();

    private static string Normalize(string name)
        => string.Join(' ', name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();

    [Fact]
    public void Resource_IsEmbeddedAndReadable()
    {
        typeof(UsdaFoodsData).Assembly.GetManifestResourceNames()
            .Should().Contain(UsdaFoodsData.ResourceName);

        using var stream = UsdaFoodsData.OpenResource();
        stream.Length.Should().BeGreaterThan(0);

        Dataset.Source.Should().Be("usda");
        Dataset.Citation.Should().Contain("chưa xác định").And.Contain("mã nội bộ SmartMacro");
    }

    [Fact]
    public void Dataset_Has377Items_WithUniqueInternalCodes1To377()
    {
        Dataset.Foods.Should().HaveCount(377);
        Dataset.Foods.Select(f => f.Code).Should().BeEquivalentTo(Enumerable.Range(1, 377));
    }

    [Fact]
    public void Categories_AreTheOriginalUsdaNames_AndEveryCategoryIsUsed()
    {
        Dataset.Categories.Should().HaveCount(19);
        Dataset.Categories.Should().OnlyHaveUniqueItems(c => c.ToUpperInvariant());
        Dataset.Categories.Should().AllSatisfy(c => c.Length.Should().BeInRange(1, 100, "cột category_name là nvarchar(100)"));
        Dataset.Categories.Should().Contain(["Vegetables and Vegetable Products", "Dairy and Egg Products", "Cereal Grains and Pasta"]);
        Dataset.Categories.Should().NotContain(["Tinh bột", "Đạm chính", "Rau củ & trái cây", "Béo & sữa"],
            "PR này giữ tên danh mục USDA gốc, không ánh xạ sang 4 nhóm (phương án A)");

        Dataset.Foods.Select(f => f.Category).Should().OnlyContain(c => Dataset.Categories.Contains(c));
        Dataset.Foods.Select(f => f.Category).Distinct().Should().HaveCount(Dataset.Categories.Count);
    }

    [Fact]
    public void DuplicateOf_PointsToTheLowestCodeWithTheSameNormalizedName()
    {
        var byCode = Dataset.Foods.ToDictionary(f => f.Code);
        foreach (var group in Dataset.Foods.GroupBy(f => Normalize(f.Name)))
        {
            var canonical = group.MinBy(f => f.Code)!;
            canonical.DuplicateOf.Should().BeNull($"mã {canonical.Code} là mục chuẩn của nhóm");
            foreach (var other in group.Where(f => f.Code != canonical.Code))
            {
                other.DuplicateOf.Should().Be(canonical.Code, $"mã {other.Code} trùng tên với mã {canonical.Code}");
                byCode[other.DuplicateOf!.Value].DuplicateOf.Should().BeNull();
            }
        }

        Dataset.Foods.Count(f => f.DuplicateOf is null).Should().Be(328);
        Dataset.Foods.Count(f => f.DuplicateOf is not null).Should().Be(49);
    }

    [Theory]
    [InlineData(31, 81)]
    [InlineData(37, 88)]
    [InlineData(55, 90)]
    public void ItemsDifferingOnlyByProgramSuffix_AreNotTreatedAsDuplicates(int withSuffix, int withoutSuffix)
    {
        // Chủ dự án chốt giữ 328 mục chuẩn: không gom các cặp chỉ khác đuôi "(Includes foods for USDA's ...)".
        var a = Dataset.Foods.Single(f => f.Code == withSuffix);
        var b = Dataset.Foods.Single(f => f.Code == withoutSuffix);
        a.Name.Should().Contain("(Includes foods for USDA's Food Distribution Program)");
        a.DuplicateOf.Should().BeNull();
        b.DuplicateOf.Should().BeNull();
    }

    [Fact]
    public void Names_AreCleaned_NoNbspOrRepeatedWhitespace()
    {
        foreach (var food in Dataset.Foods)
        {
            food.Name.Should().NotBeNullOrWhiteSpace($"mã {food.Code}");
            food.Name.Should().Be(food.Name.Trim());
            food.Name.Should().NotContain(" ", $"mã {food.Code}: NBSP đã được đổi thành khoảng trắng");
            food.Name.Should().NotContain("  ", $"mã {food.Code}");
            food.Name.Length.Should().BeLessThanOrEqualTo(200, "cột food_name là nvarchar(200)");
        }

        Dataset.Foods.Single(f => f.Code == 349).Name.Should().Be("Beef, tenderloin steak, raw");
        Dataset.Foods.Single(f => f.Code == 324).Name.Should().Be("Corn, sweet, yellow and white kernels, fresh, raw");
    }

    [Fact]
    public void SourceRef_StatesUnknownDatasetAndInternalCode()
    {
        foreach (var food in Dataset.Foods)
        {
            food.SourceRef.Should().Be($"USDA (bộ dữ liệu chưa xác định); mã nội bộ SmartMacro {food.Code}");
            food.SourceRef.Length.Should().BeLessThanOrEqualTo(100, "cột source_ref là nvarchar(100)");
        }
    }

    [Fact]
    public void Energy_IsWithinTenPercentOfAtwater_ExceptExactlyTheAgreedRows()
    {
        Dataset.Foods.Where(f => f.EnergyCheckExempt).Select(f => f.Code).Should().BeEquivalentTo(EnergyExemptCodes);

        foreach (var food in Dataset.Foods)
        {
            var atwater = 4 * food.ProteinG + 4 * food.CarbsG + 9 * food.FatG;
            var deviation = Math.Abs(food.Kcal - atwater) / atwater;
            if (food.EnergyCheckExempt)
            {
                deviation.Should().BeGreaterThan(EnergyTolerance, $"mã {food.Code} được miễn nên phải thật sự lệch quá 10%");
            }
            else
            {
                deviation.Should().BeLessThanOrEqualTo(EnergyTolerance,
                    $"mã {food.Code} {food.Name}: {food.Kcal} kcal so với 4P+4G+9L = {atwater}");
            }
        }
    }

    [Fact]
    public void NumericValues_FitDecimal62_AndVtnOnlyFieldsAreEmpty()
    {
        foreach (var food in Dataset.Foods)
        {
            foreach (var (name, value) in new[]
                     {
                         ("kcal", (decimal?)food.Kcal), ("protein", food.ProteinG), ("fat", food.FatG),
                         ("carbs", food.CarbsG), ("fiber", food.FiberG),
                     })
            {
                if (value is null) continue;
                value.Value.Should().BeInRange(0m, Decimal62Max, $"mã {food.Code} {name}");
                decimal.Round(value.Value, 2).Should().Be(value.Value, $"mã {food.Code} {name} có tối đa 2 chữ số thập phân");
            }

            food.Kcal.Should().BePositive($"mã {food.Code}");
            food.PrintedPage.Should().Be(0);
            food.PdfPage.Should().Be(0);
            food.WastePct.Should().BeNull();
        }

        Dataset.Foods.Count(f => f.FiberG is null).Should().Be(192);
    }

    [Fact]
    public void RawJson_HasNumbersForValues_AndNullOnlyWhereAllowed()
    {
        using var stream = UsdaFoodsData.OpenResource();
        using var doc = JsonDocument.Parse(stream);

        foreach (var food in doc.RootElement.GetProperty("foods").EnumerateArray())
        {
            var code = food.GetProperty("code");
            code.ValueKind.Should().Be(JsonValueKind.Number);
            foreach (var field in new[] { "kcal", "proteinG", "fatG", "carbsG" })
            {
                food.GetProperty(field).ValueKind.Should().Be(JsonValueKind.Number, $"mã {code} trường {field}");
            }

            food.GetProperty("fiberG").ValueKind.Should().BeOneOf([JsonValueKind.Number, JsonValueKind.Null], $"mã {code}");
            food.GetProperty("duplicateOf").ValueKind.Should().BeOneOf([JsonValueKind.Number, JsonValueKind.Null], $"mã {code}");
        }
    }
}
