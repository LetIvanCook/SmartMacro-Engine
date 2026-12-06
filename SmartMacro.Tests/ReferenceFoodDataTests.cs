using System.Text.Json;
using FluentAssertions;
using SmartMacro.Api.Data;

namespace SmartMacro.Tests;

/// <summary>
/// Kiểm tra file dữ liệu seed VTN-FCT 2007 nhúng trong assembly (S2-01 bước 1).
/// Đọc trực tiếp tài nguyên nhúng, không phụ thuộc file cấu hình hay đường dẫn tương đối.
/// </summary>
public class ReferenceFoodDataTests
{
    private const decimal Decimal62Max = 9999.99m;
    private const decimal EnergyTolerance = 0.05m;

    private static readonly string[] ExpectedCategories = ["Tinh bột", "Đạm chính", "Rau củ & trái cây", "Béo & sữa"];

    // Danh mục S2 -> nhóm trong sách được phép (chữ số đầu của mã số).
    private static readonly Dictionary<string, int[]> AllowedBookGroups = new()
    {
        ["Tinh bột"] = [1, 2],
        ["Đạm chính"] = [3, 7, 8, 9],
        ["Rau củ & trái cây"] = [4, 5],
        ["Béo & sữa"] = [6, 10],
    };

    private static readonly ReferenceFoodDataset Dataset = VtnFct2007Data.Load();

    [Fact]
    public void Resource_IsEmbeddedAndReadable()
    {
        typeof(VtnFct2007Data).Assembly.GetManifestResourceNames()
            .Should().Contain(VtnFct2007Data.ResourceName);

        using var stream = VtnFct2007Data.OpenResource();
        stream.Length.Should().BeGreaterThan(0);

        Dataset.Source.Should().Be("vtn_fct_2007");
        Dataset.Citation.Should().Contain("Viện Dinh dưỡng").And.Contain("2007");
    }

    [Fact]
    public void Dataset_Has114Foods_InTheFourCategories()
    {
        Dataset.Categories.Should().Equal(ExpectedCategories);
        Dataset.Foods.Should().HaveCount(114);

        var counts = Dataset.Foods.GroupBy(f => f.Category).ToDictionary(g => g.Key, g => g.Count());
        counts.Should().BeEquivalentTo(new Dictionary<string, int>
        {
            ["Tinh bột"] = 25,
            ["Đạm chính"] = 38,
            ["Rau củ & trái cây"] = 37,
            ["Béo & sữa"] = 14,
        });
    }

    [Fact]
    public void EveryFood_BelongsToExactlyOneKnownCategory_MatchingItsBookGroup()
    {
        foreach (var food in Dataset.Foods)
        {
            ExpectedCategories.Count(c => c == food.Category).Should().Be(1, $"mã {food.Code} có danh mục '{food.Category}'");
            AllowedBookGroups[food.Category].Should().Contain(food.Code / 1000, $"mã {food.Code} thuộc nhóm sách {food.Code / 1000}");
        }
    }

    [Fact]
    public void Codes_AreUnique()
    {
        Dataset.Foods.Select(f => f.Code).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void EveryFood_HasPrintedPage_AndMatchingSourceRef()
    {
        foreach (var food in Dataset.Foods)
        {
            food.PrintedPage.Should().BePositive($"mã {food.Code}");
            food.PdfPage.Should().BeGreaterThan(food.PrintedPage, $"mã {food.Code}: trang PDF luôn lớn hơn trang in");
            food.SourceRef.Should().StartWith($"VTN-FCT 2007, tr.{food.PrintedPage}", $"mã {food.Code}");
            food.SourceRef.Length.Should().BeLessThanOrEqualTo(100, "cột source_ref là nvarchar(100)");

            if (food.WastePct is null)
            {
                food.SourceRef.Should().NotContain("thải bỏ", $"mã {food.Code} không có tỷ lệ thải bỏ trong sách");
            }
            else
            {
                food.SourceRef.Should().EndWith($"; thải bỏ {food.WastePct.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)}%");
            }
        }
    }

    [Fact]
    public void Names_AreNonEmpty_Trimmed_AndStartWithUppercase()
    {
        foreach (var food in Dataset.Foods)
        {
            food.Name.Should().NotBeNullOrWhiteSpace($"mã {food.Code}");
            food.Name.Should().Be(food.Name.Trim());
            food.Name.Length.Should().BeLessThanOrEqualTo(200, "cột food_name là nvarchar(200)");
            char.IsLower(food.Name[0]).Should().BeFalse($"tên '{food.Name}' phải viết hoa chữ cái đầu");
        }
    }

    [Fact]
    public void Energy_IsWithinFivePercentOfAtwater_ExceptFlaggedRows()
    {
        foreach (var food in Dataset.Foods.Where(f => !f.EnergyCheckExempt))
        {
            var atwater = 4 * food.ProteinG + 4 * food.CarbsG + 9 * food.FatG;
            var deviation = Math.Abs(food.Kcal - atwater) / food.Kcal;
            deviation.Should().BeLessThanOrEqualTo(EnergyTolerance,
                $"mã {food.Code} {food.Name}: {food.Kcal} kcal so với 4P+4G+9L = {atwater}");
        }
    }

    [Fact]
    public void NumericValues_FitDecimal62_AndAreNonNegative()
    {
        foreach (var food in Dataset.Foods)
        {
            foreach (var (name, value) in new[]
                     {
                         ("kcal", food.Kcal), ("protein", food.ProteinG), ("fat", food.FatG), ("carbs", food.CarbsG),
                     })
            {
                value.Should().BeInRange(0m, Decimal62Max, $"mã {food.Code} {name}");
                decimal.Round(value, 2).Should().Be(value, $"mã {food.Code} {name} có tối đa 2 chữ số thập phân");
            }

            food.Kcal.Should().BePositive($"mã {food.Code}");
            food.WastePct?.Should().BeInRange(0m, 100m, $"mã {food.Code}");
        }
    }

    [Fact]
    public void RawJson_NumericFields_AreJsonNumbers_NoDashPlaceholder()
    {
        using var stream = VtnFct2007Data.OpenResource();
        using var doc = JsonDocument.Parse(stream);

        foreach (var food in doc.RootElement.GetProperty("foods").EnumerateArray())
        {
            var code = food.GetProperty("code");
            code.ValueKind.Should().Be(JsonValueKind.Number);

            foreach (var field in new[] { "kcal", "proteinG", "fatG", "carbsG", "printedPage", "pdfPage" })
            {
                food.GetProperty(field).ValueKind.Should().Be(JsonValueKind.Number, $"mã {code} trường {field}");
            }

            food.GetProperty("wastePct").ValueKind.Should().BeOneOf(
                [JsonValueKind.Number, JsonValueKind.Null], $"mã {code} trường wastePct");
        }

        doc.RootElement.GetRawText().Should().NotContain("\"-\"");
    }

    [Fact]
    public void FoodsWithMissingLipidInTheBook_AreExcluded()
    {
        // 8 món có lipid "-" trong sách bị loại theo quyết định của chủ dự án (S2-01 bước 1).
        int[] excluded = [1020, 2007, 4002, 4029, 4080, 4086, 5014, 5044];
        Dataset.Foods.Select(f => f.Code).Should().NotIntersectWith(excluded);
    }
}
