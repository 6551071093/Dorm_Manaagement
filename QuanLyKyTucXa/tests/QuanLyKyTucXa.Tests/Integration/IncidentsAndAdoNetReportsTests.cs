using QuanLyKyTucXa.Infrastructure;
using QuanLyKyTucXa.Infrastructure.AdoNet;
using QuanLyKyTucXa.Infrastructure.Services;

namespace QuanLyKyTucXa.Tests.Integration;

[Collection("SqlIntegration")]
[Trait("Category", "SqlIntegration")]
public sealed class IncidentsAndAdoNetReportsTests(SqlTestDatabaseFixture fixture)
{
    [Fact]
    public async Task StudentReportsIncident_AndStaffResolvesWithCost()
    {
        await fixture.ResetSampleDataAsync();
        var student = await fixture.LoginAsync("sv2026001", "SinhVien@123");
        var staff = await fixture.LoginAsync("nhanvien01", "NhanVien@123");

        var personal = new PersonalService(fixture.CreateDb, student);
        await personal.ReportIncidentAsync("Hỏng vòi nước test", "Vòi nước bồn rửa bị rò rỉ mạnh.");

        var suCoService = new SuCoService(fixture.CreateDb, staff);
        var (rows, _) = await suCoService.SearchAsync("Mới tiếp nhận", "Tất cả", "Hỏng vòi nước test");
        var created = Assert.Single(rows);

        await suCoService.UpdateHandlingAsync(new IncidentUpdateInput(
            created.MaSuCo,
            "Khẩn cấp",
            "Đã giải quyết",
            "Nguyễn Văn Kỹ Thuật",
            150_000m,
            DateTime.Now));

        var (resolvedRows, _) = await suCoService.SearchAsync("Đã giải quyết", "Khẩn cấp", "Hỏng vòi nước test");
        var resolved = Assert.Single(resolvedRows);
        Assert.Equal(150_000m, resolved.ChiPhiSuaChua);
    }

    [Fact]
    public async Task AdoBaoCaoRepository_AllFiveMethods_AndExactMaToaFiltering()
    {
        await fixture.ResetSampleDataAsync();
        var admin = await fixture.LoginAsync("admin", "Admin@123");
        var ado = new AdoBaoCaoRepository(fixture.ConnectionString);
        var reportService = new ThongKeService(fixture.CreateDb, fixture.ConnectionString, admin);

        var summary = await ado.GetDashboardSummaryAsync();
        Assert.True(summary.TongPhong >= 5);
        Assert.True(summary.TongGiuong >= 22);

        var revenueEmptyYear = await ado.GetMonthlyRevenueAsync(2019);
        Assert.Equal(12, revenueEmptyYear.Count);
        Assert.All(revenueEmptyYear, r => Assert.Equal(0m, r.TongDoanhThu));

        var occupancy = await ado.GetTowerOccupancyAsync();
        Assert.NotEmpty(occupancy);

        var incidentCosts = await ado.GetIncidentCostByMonthAsync(2019);
        Assert.Equal(12, incidentCosts.Count);

        var overdueAll = await ado.GetOverdueInvoicesAsync();
        Assert.All(overdueAll, r => Assert.True(r.ConNo >= 0m));

        // Tạo tòa "A" (prefix của "A1") để xác nhận lọc MaToa chính xác, không dính nhầm "A1"
        var roomOps = new RoomOperationsService(fixture.CreateDb, admin);
        await roomOps.SaveTowerAsync(new ToaNha
        {
            MaToa = "A",
            TenToa = "Tòa A test",
            LoaiToa = "Nam",
            SoTang = 3,
            TrangThai = "Hoạt động"
        }, isNew: true);

        var overdueTowerA = await reportService.GetOverdueInvoicesAdoAsync(null, null, "A", null);
        Assert.All(overdueTowerA, r => Assert.Equal("A", r.MaToa));
    }

    [Fact]
    public async Task AdoBaoCaoRepository_FallsBackWhenLegacyProcedureLacksMaToaColumn()
    {
        await fixture.ResetSampleDataAsync();
        var ado = new AdoBaoCaoRepository(fixture.ConnectionString);
        try
        {
            await fixture.ExecuteSqlBatchesAsync(fixture.ConnectionString, """
                ALTER PROCEDURE dbo.sp_GetSinhVienChuaThanhToanHoaDon
                    @Thang INT = NULL,
                    @Nam INT = NULL
                AS
                BEGIN
                    SET NOCOUNT ON;
                    SELECT
                        hd.MaHoaDon,
                        hd.MaHopDong,
                        sv.MaSV,
                        sv.HoTen AS TenSinhVien,
                        sv.SoDienThoai,
                        p.MaPhong,
                        p.TenPhong,
                        t.TenToa,
                        hd.Thang,
                        hd.Nam,
                        hd.TongTien,
                        ISNULL(tt.DaThanhToan, 0) AS DaThanhToan,
                        CASE WHEN hd.TongTien - ISNULL(tt.DaThanhToan, 0) > 0 THEN hd.TongTien - ISNULL(tt.DaThanhToan, 0) ELSE 0 END AS ConNo,
                        hd.HanThanhToan,
                        hd.TrangThai
                    FROM dbo.HoaDon hd
                    INNER JOIN dbo.SinhVien sv ON sv.MaSV = hd.MaSV
                    INNER JOIN dbo.Phong p ON p.MaPhong = hd.MaPhong
                    INNER JOIN dbo.ToaNha t ON t.MaToa = p.MaToa
                    LEFT JOIN (
                        SELECT MaHoaDon, SUM(SoTien) AS DaThanhToan
                        FROM dbo.ThanhToan
                        GROUP BY MaHoaDon
                    ) tt ON tt.MaHoaDon = hd.MaHoaDon
                    WHERE hd.TrangThai IN (N'Chưa thanh toán', N'Thanh toán một phần', N'Quá hạn')
                      AND (@Thang IS NULL OR hd.Thang = @Thang)
                      AND (@Nam IS NULL OR hd.Nam = @Nam)
                    ORDER BY hd.HanThanhToan ASC;
                END
                """);

            var rows = await ado.GetOverdueInvoicesAsync();
            Assert.NotEmpty(rows);
            Assert.All(rows, r => Assert.False(string.IsNullOrWhiteSpace(r.MaToa)));
        }
        finally
        {
            await fixture.ExecuteScriptFileAsync("03_StoredProcedures_Views.sql");
        }
    }

    [Fact]
    public async Task RoomOperationsService_GetRoomsForBedAdditionAsync_ExcludesRoomsUnderMaintenance()
    {
        await fixture.ResetSampleDataAsync();
        var admin = await fixture.LoginAsync("admin", "Admin@123");
        var roomService = new PhongGiuongService(fixture.CreateDb, admin);
        var roomOps = new RoomOperationsService(fixture.CreateDb, admin);

        // Phòng A1-201 mẫu không có người ở -> chuyển sang "Đang sửa chữa" để kiểm tra lọc.
        var room = await roomService.GetAsync("A1-201");
        room.TrangThai = "Đang sửa chữa";
        await roomService.SaveAsync(room, isNew: false);

        var options = await roomOps.GetRoomsForBedAdditionAsync();
        Assert.NotEmpty(options);
        Assert.DoesNotContain(options, x => x.MaPhong == "A1-201");
        Assert.Contains(options, x => x.MaPhong == "A1-101");
    }
}
