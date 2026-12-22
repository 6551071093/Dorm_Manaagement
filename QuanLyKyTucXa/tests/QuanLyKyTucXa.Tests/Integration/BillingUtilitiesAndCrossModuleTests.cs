using Microsoft.EntityFrameworkCore;
using QuanLyKyTucXa.Infrastructure.Services;

namespace QuanLyKyTucXa.Tests.Integration;

[Collection("SqlIntegration")]
[Trait("Category", "SqlIntegration")]
public sealed class BillingUtilitiesAndCrossModuleTests(SqlTestDatabaseFixture fixture)
{
    [Fact]
    public async Task UtilityRates_FiltersByEffectiveDate_AndIgnoresNonUtilityServices()
    {
        await fixture.ResetSampleDataAsync();
        var admin = await fixture.LoginAsync("admin", "Admin@123");
        var utilService = new DienNuocService(fixture.CreateDb, admin);

        var today = DateOnly.FromDateTime(DateTime.Today);
        var nextYear = today.AddYears(1);

        await utilService.SavePriceAsync(new PriceEdit
        {
            TenDichVu = "Phí sạc xe điện",
            DonViTinh = "lượt",
            DonGia = 99_999m,
            NgayApDung = today,
            TrangThai = true
        });
        await utilService.SavePriceAsync(new PriceEdit
        {
            TenDichVu = "Nước uống đóng bình",
            DonViTinh = "bình",
            DonGia = 88_888m,
            NgayApDung = today,
            TrangThai = true
        });
        await utilService.SavePriceAsync(new PriceEdit
        {
            TenDichVu = "Tiền điện sinh hoạt",
            DonViTinh = "kWh",
            DonGia = 4_000m,
            NgayApDung = today,
            TrangThai = true
        });
        await utilService.SavePriceAsync(new PriceEdit
        {
            TenDichVu = "Tiền điện sinh hoạt",
            DonViTinh = "kWh",
            DonGia = 9_000m,
            NgayApDung = nextYear,
            TrangThai = true
        });

        var currentRates = await utilService.GetActiveUtilityRatesAsync(today);
        Assert.Equal(4_000m, currentRates.ElectricityPrice);
        Assert.NotEqual(88_888m, currentRates.WaterPrice);

        var futureRates = await utilService.GetActiveUtilityRatesAsync(nextYear);
        Assert.Equal(9_000m, futureRates.ElectricityPrice);
    }

    [Fact]
    public async Task MonthlyBilling_MergesIntoCompensationOnlyInvoice_PreservingPaymentAndRecalculatingDebt()
    {
        await fixture.ResetSampleDataAsync();
        var admin = await fixture.LoginAsync("admin", "Admin@123");
        var roomOps = new RoomOperationsService(fixture.CreateDb, admin);
        var utilService = new DienNuocService(fixture.CreateDb, admin);
        var invoiceService = new HoaDonService(fixture.CreateDb, admin);

        // Tìm 1 hợp đồng hiệu lực chưa có hóa đơn trong tháng hiện tại
        var targetMonth = DateTime.Today.Month;
        var targetYear = DateTime.Today.Year;

        string contractId;
        string oldRoomId;
        await using (var db = fixture.CreateDb())
        {
            var c = await db.HopDongs.AsNoTracking()
                .Include(x => x.MaGiuongNavigation)
                .FirstAsync(x => x.TrangThai == "Hiệu lực");
            contractId = c.MaHopDong;
            oldRoomId = c.MaGiuongNavigation.MaPhong;
        }

        // Dọn hóa đơn mẫu cũ của hợp đồng này trong DB test để đảm bảo công nợ = 0 trước khi chuyển phòng
        await using (var db = fixture.CreateDb())
        {
            var existingIds = await db.HoaDons
                .Where(x => x.MaHopDong == contractId)
                .Select(x => x.MaHoaDon)
                .ToListAsync();
            foreach (var id in existingIds)
            {
                await db.ThanhToans.Where(x => x.MaHoaDon == id).ExecuteDeleteAsync();
                await db.ChiTietHoaDons.Where(x => x.MaHoaDon == id).ExecuteDeleteAsync();
                await db.HoaDons.Where(x => x.MaHoaDon == id).ExecuteDeleteAsync();
            }
        }

        var availableBeds = await roomOps.GetAvailableBedsAsync(contractId);
        Assert.NotEmpty(availableBeds);
        var newBed = availableBeds.First();
        var newRoomId = newBed.RoomId;

        // Chuyển phòng có bồi thường 100,000đ -> tạo hóa đơn BT-... đã thu đủ
        await roomOps.TransferAsync(
            contractId,
            newBed.BedId,
            "Hỏng ổ cắm khi chuyển phòng",
            assetsInspected: true,
            compensationCollected: true,
            paymentMethod: "Tiền mặt",
            [new HandoverAssetLine("Ổ cắm điện", 1, 0, "Tốt", "Mất", 100_000m, "Làm hỏng")]);

        // Đảm bảo có chỉ số điện nước tháng hiện tại cho phòng mới
        await using (var db = fixture.CreateDb())
        {
            await db.ChiSoDienNuocs
                .Where(x => x.MaPhong == newRoomId && x.Thang == targetMonth && x.Nam == targetYear)
                .ExecuteDeleteAsync();
        }
        await utilService.SaveReadingAsync(new UtilityReadingEdit
        {
            MaPhong = newRoomId,
            Thang = targetMonth,
            Nam = targetYear,
            ChiSoDienDau = 100,
            ChiSoDienCuoi = 120,
            ChiSoNuocDau = 10,
            ChiSoNuocCuoi = 15,
            NgayGhi = DateOnly.FromDateTime(DateTime.Today)
        });

        var summary = await invoiceService.GenerateForRoomAsync(
            newRoomId,
            targetMonth,
            targetYear,
            DateOnly.FromDateTime(DateTime.Today.AddDays(10)),
            recalculateUnpaid: false);

        Assert.True(summary.InvoicesUpdated >= 1 || summary.InvoicesCreated >= 1);

        var invoices = await invoiceService.ListAsync(targetMonth, targetYear, newRoomId);
        var merged = invoices.Single(x => x.MaHopDong == contractId);
        var detail = await invoiceService.GetDetailAsync(merged.MaHoaDon);

        Assert.Contains(detail.Items, l => l.LoaiTien == "Bồi thường tài sản phòng");
        Assert.Contains(detail.Items, l => l.LoaiTien == "Tiền phòng");
        Assert.Contains(detail.Items, l => l.LoaiTien == "Tiền điện");
        Assert.Contains(detail.Items, l => l.LoaiTien == "Tiền nước");
        Assert.Equal(100_000m, detail.Invoice.DaThanhToan);
        Assert.True(detail.Invoice.TongTien > 100_000m);
        Assert.Equal(detail.Invoice.TongTien - 100_000m, detail.Invoice.ConNo);
    }

    [Fact]
    public async Task RecalculateUnpaid_PreservesManualExtraCharge()
    {
        await fixture.ResetSampleDataAsync();
        var admin = await fixture.LoginAsync("admin", "Admin@123");
        var utilService = new DienNuocService(fixture.CreateDb, admin);
        var invoiceService = new HoaDonService(fixture.CreateDb, admin);

        const string roomId = "A1-101";
        const int month = 11;
        const int year = 2027;

        await utilService.SaveReadingAsync(new UtilityReadingEdit
        {
            MaPhong = roomId,
            Thang = month,
            Nam = year,
            ChiSoDienDau = 200,
            ChiSoDienCuoi = 210,
            ChiSoNuocDau = 20,
            ChiSoNuocCuoi = 22,
            NgayGhi = new DateOnly(year, month, 25)
        });

        await invoiceService.GenerateForRoomAsync(roomId, month, year, new DateOnly(year, month, 28), recalculateUnpaid: false);
        var invoice = (await invoiceService.ListAsync(month, year, roomId)).First();

        var priceId = await utilService.SavePriceAsync(new PriceEdit
        {
            TenDichVu = "Phí gửi xe đạp",
            DonViTinh = "tháng",
            DonGia = 50_000m,
            NgayApDung = new DateOnly(year, month, 1),
            TrangThai = true
        });
        await invoiceService.AddExtraChargeAsync(invoice.MaHoaDon, priceId, 1, "Phụ phí tháng 11");
        await invoiceService.GenerateForRoomAsync(roomId, month, year, new DateOnly(year, month, 28), recalculateUnpaid: true);

        var detail = await invoiceService.GetDetailAsync(invoice.MaHoaDon);
        Assert.Contains(detail.Items, l => l.LoaiTien == "Phí gửi xe đạp" && l.ThanhTien == 50_000m);
    }

    [Fact]
    public async Task CancelInvoice_ExcludedFromDebtView_AndTriggersDoNotResurrect()
    {
        await fixture.ResetSampleDataAsync();
        var admin = await fixture.LoginAsync("admin", "Admin@123");
        var utilService = new DienNuocService(fixture.CreateDb, admin);
        var invoiceService = new HoaDonService(fixture.CreateDb, admin);

        const string roomId = "A1-101";
        const int month = 10;
        const int year = 2027;

        await utilService.SaveReadingAsync(new UtilityReadingEdit
        {
            MaPhong = roomId,
            Thang = month,
            Nam = year,
            ChiSoDienDau = 10,
            ChiSoDienCuoi = 20,
            ChiSoNuocDau = 1,
            ChiSoNuocCuoi = 2,
            NgayGhi = new DateOnly(year, month, 20)
        });

        await invoiceService.GenerateForRoomAsync(roomId, month, year, new DateOnly(year, month, 28), recalculateUnpaid: false);
        var invoice = (await invoiceService.ListAsync(month, year, roomId)).First();

        await invoiceService.CancelInvoiceAsync(invoice.MaHoaDon, "Lập nhầm kỳ test");

        await using var db = fixture.CreateDb();
        var inDebtView = await db.VwCongNoHoaDons.AsNoTracking().AnyAsync(x => x.MaHoaDon == invoice.MaHoaDon);
        Assert.False(inDebtView);

        // Chèn thử 1 dòng chi tiết để trigger TR_ChiTietHoaDon_CapNhatTongTien chạy -> trạng thái vẫn phải giữ 'Hủy'
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT dbo.ChiTietHoaDon(MaHoaDon, LoaiTien, SoLuong, DonGia, ThanhTien, GhiChu)
            VALUES({invoice.MaHoaDon}, N'Phí kiểm thử', 1, 10000, 10000, N'Test trigger');
            """);

        var statusAfterTrigger = await db.HoaDons.AsNoTracking()
            .Where(x => x.MaHoaDon == invoice.MaHoaDon)
            .Select(x => x.TrangThai)
            .SingleAsync();
        Assert.Equal("Hủy", statusAfterTrigger);
    }
}
