using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using QuanLyKyTucXa.Infrastructure.Services;

namespace QuanLyKyTucXa.Tests.Integration;

[Collection("SqlIntegration")]
[Trait("Category", "SqlIntegration")]
public sealed class DatabaseSchemaAndHandoffTests(SqlTestDatabaseFixture fixture)
{
    [Fact]
    public async Task Schema_HasAllExpectedTablesViewsProceduresTriggersAndFilteredIndexes()
    {
        await using var conn = new SqlConnection(fixture.ConnectionString);
        await conn.OpenAsync();

        async Task<int> ScalarInt(string sql)
        {
            await using var cmd = new SqlCommand(sql, conn);
            return Convert.ToInt32(await cmd.ExecuteScalarAsync());
        }

        Assert.Equal(22, await ScalarInt("SELECT COUNT(*) FROM sys.tables WHERE is_ms_shipped = 0"));
        Assert.Equal(4, await ScalarInt("SELECT COUNT(*) FROM sys.views WHERE is_ms_shipped = 0"));
        Assert.Equal(4, await ScalarInt("SELECT COUNT(*) FROM sys.procedures WHERE is_ms_shipped = 0"));
        Assert.Equal(3, await ScalarInt("SELECT COUNT(*) FROM sys.triggers WHERE is_disabled = 0"));
        Assert.Equal(2, await ScalarInt("""
            SELECT COUNT(*) FROM sys.indexes
            WHERE name IN (N'UQ_HopDong_Giuong_HieuLuc', N'UQ_HopDong_SinhVien_HieuLuc')
              AND is_unique = 1 AND has_filter = 1
            """));
    }

    [Fact]
    public async Task DataHandoffService_ExportsAndReimportsIncludingScript07Tables()
    {
        await fixture.ResetSampleDataAsync();
        var admin = await fixture.LoginAsync("admin", "Admin@123");

        var assetService = new RoomAssetHandoverService(fixture.CreateDb, admin);
        await assetService.SaveRoomAssetAsync(new RoomAssetRow(0, "A1-101", "Quạt trần Test", 2, "Tốt", "Mới lắp"), isNew: true);

        await using (var db = fixture.CreateDb())
        {
            var contract = await db.HopDongs.AsNoTracking().FirstAsync(x => x.TrangThai == "Hiệu lực");
            var roomId = await db.Giuongs.Where(x => x.MaGiuong == contract.MaGiuong).Select(x => x.MaPhong).SingleAsync();
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT dbo.BienBanBanGiao(MaHopDong, MaPhong, MaGiuong, LoaiBienBan, NguoiLap, GhiChu)
                VALUES({contract.MaHopDong}, {roomId}, {contract.MaGiuong}, N'Nhận phòng', N'Admin Test', N'Bàn giao test');
                INSERT dbo.ChiTietBienBanBanGiao(MaBienBan, TenTaiSan, SoLuongBanGiao, SoLuongThucTe, TinhTrangBanGiao, TinhTrangThucTe, TienBoiThuong, GhiChu)
                VALUES(SCOPE_IDENTITY(), N'Quạt trần Test', 2, 2, N'Tốt', N'Tốt', 0, N'Đủ số lượng');
                """);
        }

        var tempSql = Path.Combine(Path.GetTempPath(), $"ktx_handoff_{Guid.NewGuid():N}.sql");
        try
        {
            var handoff = new DataHandoffService(fixture.CreateDb, admin);
            var result = await handoff.ExportAsync(tempSql);
            Assert.True(result.Tables >= 19);

            var exportedSql = await File.ReadAllTextAsync(tempSql);
            Assert.Contains("USE [QuanLyKTXDB];", exportedSql);
            Assert.Contains("TaiSanPhong", exportedSql);
            Assert.Contains("BienBanBanGiao", exportedSql);
            Assert.Contains("ChiTietBienBanBanGiao", exportedSql);

            var testSql = exportedSql.Replace("QuanLyKTXDB", SqlTestDatabaseFixture.TestDatabaseName, StringComparison.OrdinalIgnoreCase);
            await fixture.ExecuteSqlBatchesAsync(fixture.ConnectionString, testSql);

            await using var verifyDb = fixture.CreateDb();
            var assetCount = await verifyDb.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS [Value] FROM dbo.TaiSanPhong").SingleAsync();
            var minuteCount = await verifyDb.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS [Value] FROM dbo.BienBanBanGiao").SingleAsync();
            var detailCount = await verifyDb.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS [Value] FROM dbo.ChiTietBienBanBanGiao").SingleAsync();

            Assert.Equal(1, assetCount);
            Assert.Equal(1, minuteCount);
            Assert.Equal(1, detailCount);
        }
        finally
        {
            if (File.Exists(tempSql)) File.Delete(tempSql);
        }
    }
}
