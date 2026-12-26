using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using QuanLyKyTucXa.Infrastructure;
using QuanLyKyTucXa.Infrastructure.Services;

namespace QuanLyKyTucXa.Tests.Integration;

[Collection("SqlIntegration")]
[Trait("Category", "SqlIntegration")]
public sealed class ResidentAndRoomLifecycleTests(SqlTestDatabaseFixture fixture)
{
    [Fact]
    public async Task SinhVien_Crud_WithEmptyAndValidEmail()
    {
        await fixture.ResetSampleDataAsync();
        var admin = await fixture.LoginAsync("admin", "Admin@123");
        var service = new SinhVienService(fixture.CreateDb, admin);

        var sv = new SinhVien
        {
            MaSv = "SV2099100",
            HoTen = "Nguyễn Văn Không Email",
            NgaySinh = new DateOnly(2005, 4, 10),
            GioiTinh = "Nam",
            Cccd = "001205999100",
            SoDienThoai = "0977111100",
            Email = "",
            Lop = "CNTT1-K17",
            Khoa = "Công nghệ thông tin"
        };

        await service.SaveAsync(sv, isNew: true);
        var loaded = await service.GetAsync("SV2099100");
        Assert.Null(loaded.Email);

        loaded.Email = "CoEmail@KTX.EDU.VN";
        await service.SaveAsync(loaded, isNew: false);
        var updated = await service.GetAsync("SV2099100");
        Assert.Equal("coemail@ktx.edu.vn", updated.Email);

        await service.DeleteAsync("SV2099100");
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.GetAsync("SV2099100"));
    }

    [Fact]
    public async Task FullOnboardingFlow_TriggersSyncBedRoomStudentAndCreatesEntryMinute()
    {
        await fixture.ResetSampleDataAsync();
        var admin = await fixture.LoginAsync("admin", "Admin@123");
        var staff = await fixture.LoginAsync("nhanvien01", "NhanVien@123");

        var assetService = new RoomAssetHandoverService(fixture.CreateDb, admin);
        await assetService.SaveRoomAssetAsync(new RoomAssetRow(0, "A1-102", "Bàn học", 2, "Tốt", null), isNew: true);

        var regService = new DangKyKtxService(fixture.CreateDb, staff);
        var appId = await regService.SubmitAsync("SV2026006", "A1-102", 2, "2026-2027", "Đăng ký test");
        var beds = await regService.GetAvailableBedsAsync(appId);
        Assert.NotEmpty(beds);
        var chosenBed = beds.First().MaGiuong;

        await regService.ApproveAsync(appId, chosenBed, DateOnly.FromDateTime(DateTime.Today), DateOnly.FromDateTime(DateTime.Today.AddMonths(6)), 600_000m, staff.UserId);

        await using var db = fixture.CreateDb();
        var bed = await db.Giuongs.AsNoTracking().SingleAsync(x => x.MaGiuong == chosenBed);
        var student = await db.SinhViens.AsNoTracking().SingleAsync(x => x.MaSv == "SV2026006");
        var room = await db.Phongs.AsNoTracking().SingleAsync(x => x.MaPhong == "A1-102");
        var contract = await db.HopDongs.AsNoTracking().SingleAsync(x => x.MaSv == "SV2026006" && x.TrangThai == "Hiệu lực");
        var entryCount = await db.Database.SqlQuery<int>(
            $"SELECT COUNT(*) AS [Value] FROM dbo.BienBanBanGiao WHERE MaHopDong = {contract.MaHopDong} AND LoaiBienBan = N'Nhận phòng'").SingleAsync();

        Assert.Equal("Đang sử dụng", bed.TrangThai);
        Assert.Equal("Đang ở", student.TrangThai);
        Assert.True(room.SoNguoiHienTai >= 1);
        Assert.Equal(1, entryCount);
    }

    [Fact]
    public async Task FilteredUniqueIndexes_BlockDuplicateActiveContractForBedOrStudent()
    {
        await fixture.ResetSampleDataAsync();
        await using var db = fixture.CreateDb();
        var active = await db.HopDongs.AsNoTracking().FirstAsync(x => x.TrangThai == "Hiệu lực");

        // Trùng giường hiệu lực
        db.HopDongs.Add(new HopDong
        {
            MaHopDong = "HD-DUP-BED",
            MaSv = "SV2026006",
            MaGiuong = active.MaGiuong,
            NgayBatDau = DateOnly.FromDateTime(DateTime.Today),
            NgayKetThuc = DateOnly.FromDateTime(DateTime.Today.AddMonths(3)),
            TienPhongThang = 500_000m,
            TrangThai = "Hiệu lực"
        });
        await Assert.ThrowsAnyAsync<Exception>(() => db.SaveChangesAsync());
        db.ChangeTracker.Clear();

        // Trùng sinh viên hiệu lực
        var freeBed = await db.Giuongs.AsNoTracking().FirstAsync(x => x.TrangThai == "Trống");
        db.HopDongs.Add(new HopDong
        {
            MaHopDong = "HD-DUP-SV",
            MaSv = active.MaSv,
            MaGiuong = freeBed.MaGiuong,
            NgayBatDau = DateOnly.FromDateTime(DateTime.Today),
            NgayKetThuc = DateOnly.FromDateTime(DateTime.Today.AddMonths(3)),
            TienPhongThang = 500_000m,
            TrangThai = "Hiệu lực"
        });
        await Assert.ThrowsAnyAsync<Exception>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task PhongGiuongService_BlocksSettingOccupiedRoomToRepairing()
    {
        await fixture.ResetSampleDataAsync();
        var admin = await fixture.LoginAsync("admin", "Admin@123");
        var service = new PhongGiuongService(fixture.CreateDb, admin);

        var occupiedRoom = await service.GetAsync("A1-101");
        Assert.True(occupiedRoom.SoNguoiHienTai > 0);
        occupiedRoom.TrangThai = "Đang sửa chữa";

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.SaveAsync(occupiedRoom, isNew: false));
    }

    [Fact]
    public async Task HandoverChecklist_UsesOnlyEntryMinuteBaseline_WithZeroCompensation()
    {
        await fixture.ResetSampleDataAsync();
        var admin = await fixture.LoginAsync("admin", "Admin@123");
        var assetService = new RoomAssetHandoverService(fixture.CreateDb, admin);
        var roomOps = new RoomOperationsService(fixture.CreateDb, admin);

        await using var db = fixture.CreateDb();
        var contract = await db.HopDongs.AsNoTracking()
            .Include(x => x.MaGiuongNavigation)
            .FirstAsync(x => x.TrangThai == "Hiệu lực");
        var roomId = contract.MaGiuongNavigation.MaPhong;

        // Tạo 1 biên bản Nhận phòng gốc (bồi thường = 0) và 1 biên bản Chuyển phòng sau đó có bồi thường > 0
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT dbo.BienBanBanGiao(MaHopDong, MaPhong, MaGiuong, LoaiBienBan, NguoiLap, GhiChu)
            VALUES({contract.MaHopDong}, {roomId}, {contract.MaGiuong}, N'Nhận phòng', N'Admin', N'Gốc');
            DECLARE @m1 INT = SCOPE_IDENTITY();
            INSERT dbo.ChiTietBienBanBanGiao(MaBienBan, TenTaiSan, SoLuongBanGiao, SoLuongThucTe, TinhTrangBanGiao, TinhTrangThucTe, TienBoiThuong)
            VALUES(@m1, N'Giường tầng', 1, 1, N'Tốt', N'Tốt', 0);

            INSERT dbo.BienBanBanGiao(MaHopDong, MaPhong, MaGiuong, LoaiBienBan, NguoiLap, GhiChu)
            VALUES({contract.MaHopDong}, {roomId}, {contract.MaGiuong}, N'Chuyển phòng', N'Admin', N'Chuyển');
            DECLARE @m2 INT = SCOPE_IDENTITY();
            INSERT dbo.ChiTietBienBanBanGiao(MaBienBan, TenTaiSan, SoLuongBanGiao, SoLuongThucTe, TinhTrangBanGiao, TinhTrangThucTe, TienBoiThuong)
            VALUES(@m2, N'Tài sản chuyển phòng', 1, 0, N'Tốt', N'Mất', 500000);
            """);

        var checklist = await assetService.GetChecklistAsync(contract.MaHopDong);
        Assert.True(checklist.HasSavedBaseline);
        Assert.Single(checklist.Items);
        Assert.Equal("Giường tầng", checklist.Items[0].Name);
        Assert.All(checklist.Items, item => Assert.Equal(0m, item.Compensation));

        // Kiểm chứng gia hạn không công nợ
        var hasDebt = (await roomOps.GetContractsAsync(contract.MaHopDong)).Single().Outstanding > 0;
        if (!hasDebt)
        {
            var newEnd = contract.NgayKetThuc.AddMonths(3);
            await roomOps.RenewAsync(contract.MaHopDong, newEnd);
            var renewed = (await roomOps.GetContractsAsync(contract.MaHopDong)).Single();
            Assert.Equal(newEnd, renewed.End);
        }
    }
}
