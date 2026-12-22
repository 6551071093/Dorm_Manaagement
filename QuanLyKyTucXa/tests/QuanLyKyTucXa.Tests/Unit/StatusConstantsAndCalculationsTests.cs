using System.Text.RegularExpressions;
using QuanLyKyTucXa.Infrastructure.Services;

namespace QuanLyKyTucXa.Tests.Unit;

[Trait("Category", "Unit")]
public sealed class StatusConstantsAndCalculationsTests
{
    private static decimal SplitShare(decimal total, int count, int index)
    {
        if (total <= 0m) return 0m;
        var baseShare = Math.Floor(total / count);
        var remainder = (long)(total - baseShare * count);
        return index < remainder ? baseShare + 1m : baseShare;
    }

    [Theory]
    [InlineData(100_000, 3)]
    [InlineData(100_001, 3)]
    [InlineData(55_555, 4)]
    [InlineData(1, 6)]
    [InlineData(0, 4)]
    [InlineData(123_456, 7)]
    public void SplitShare_DistributesRemainderWithoutRoundingLoss(decimal total, int count)
    {
        var shares = Enumerable.Range(0, count).Select(i => SplitShare(total, count, i)).ToList();
        Assert.Equal(total, shares.Sum());
        Assert.True(shares.Max() - shares.Min() <= 1m);
    }

    [Fact]
    public void StatusConstants_MatchSqlCheckConstraints()
    {
        var root = FindRepoRoot();
        var sql01 = File.ReadAllText(Path.Combine(root, "database", "scripts", "01_CreateDatabase_Tables.sql"));
        var sql07 = File.ReadAllText(Path.Combine(root, "database", "scripts", "07_UpdateSchema_RoomAssetsHandover.sql"));

        var suCoStatus = ExtractCheckValues(sql01, "CK_SuCo_TrangThai");
        var suCoPriority = ExtractCheckValues(sql01, "CK_SuCo_MucDoUuTien");
        var roomAssetCondition = ExtractCheckValues(sql07, "CK_TaiSanPhong_TinhTrang");
        var handoverType = ExtractCheckValues(sql07, "CK_BienBanBanGiao_Loai");

        Assert.Equal(SuCoService.StatusOptions.OrderBy(x => x), suCoStatus.OrderBy(x => x));
        Assert.Equal(SuCoService.PriorityOptions.OrderBy(x => x), suCoPriority.OrderBy(x => x));
        Assert.Equal(new[] { "Bảo trì", "Hư hỏng", "Tốt" }, roomAssetCondition.OrderBy(x => x));
        Assert.Equal(new[] { "Chuyển phòng", "Nhận phòng", "Trả phòng" }, handoverType.OrderBy(x => x));
    }

    private static List<string> ExtractCheckValues(string sql, string constraintName)
    {
        var match = Regex.Match(sql, $@"CONSTRAINT\s+{Regex.Escape(constraintName)}\s+CHECK\s*\([^)]*IN\s*\(([^)]+)\)", RegexOptions.IgnoreCase);
        Assert.True(match.Success, $"Không tìm thấy constraint {constraintName} trong script SQL.");
        return Regex.Matches(match.Groups[1].Value, @"N'([^']+)'")
            .Select(m => m.Groups[1].Value)
            .ToList();
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "database", "scripts")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Không tìm thấy thư mục database/scripts.");
    }
}
