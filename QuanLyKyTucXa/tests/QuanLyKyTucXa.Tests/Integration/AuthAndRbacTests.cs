using QuanLyKyTucXa.Infrastructure;
using QuanLyKyTucXa.Infrastructure.Services;

namespace QuanLyKyTucXa.Tests.Integration;

[Collection("SqlIntegration")]
[Trait("Category", "SqlIntegration")]
public sealed class AuthAndRbacTests(SqlTestDatabaseFixture fixture)
{
    [Fact]
    public async Task Login_AllThreeRoles_Succeeds()
    {
        await fixture.ResetSampleDataAsync();

        var admin = await fixture.LoginAsync("admin", "Admin@123");
        var staff = await fixture.LoginAsync("nhanvien01", "NhanVien@123");
        var student = await fixture.LoginAsync("sv2026001", "SinhVien@123");

        Assert.True(admin.IsAdmin);
        Assert.True(staff.IsStaff);
        Assert.False(staff.IsAdmin);
        Assert.True(student.IsStudent);
        Assert.Equal("SV2026001", student.StudentId);
    }

    [Fact]
    public async Task Login_InvalidUsernameOrPassword_ReturnsUnifiedMessage()
    {
        await fixture.ResetSampleDataAsync();
        var auth = new AuthService(fixture.CreateDb);

        var unknownUserEx = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            auth.LoginAsync("khongtontai_xyz", "Wrong@123!"));
        var wrongPasswordEx = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            auth.LoginAsync("nhanvien01", "Wrong@123!"));

        Assert.Equal(unknownUserEx.Message, wrongPasswordEx.Message);
    }

    [Fact]
    public async Task Login_LocksAfterFiveFailures_AndAdminUnlockClearsBothDbAndMemory()
    {
        await fixture.ResetSampleDataAsync();
        var auth = new AuthService(fixture.CreateDb);

        for (var i = 0; i < 5; i++)
            await Assert.ThrowsAsync<InvalidOperationException>(() => auth.LoginAsync("sv2026002", "Wrong@999!"));

        // Đúng mật khẩu cũng vẫn bị khóa.
        await Assert.ThrowsAsync<InvalidOperationException>(() => auth.LoginAsync("sv2026002", "SinhVien@123"));

        var admin = await fixture.LoginAsync("admin", "Admin@123");
        var userService = new NguoiDungService(fixture.CreateDb, admin);
        var users = await userService.ListAsync();
        var lockedUser = users.Single(x => x.Username == "sv2026002");
        Assert.False(lockedUser.Enabled);
        Assert.True(lockedUser.LoginLocked);

        await userService.ToggleLockAsync(lockedUser.Id);

        var unlockedSession = await fixture.LoginAsync("sv2026002", "SinhVien@123");
        Assert.Equal("sv2026002", unlockedSession.Username);
    }

    [Fact]
    public async Task StudentRole_BlockedFromAdminAndStaffActions_AndIsolatedByMaSv()
    {
        await fixture.ResetSampleDataAsync();
        var student = await fixture.LoginAsync("sv2026001", "SinhVien@123");

        var userService = new NguoiDungService(fixture.CreateDb, student);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => userService.ListAsync());

        var roomService = new PhongGiuongService(fixture.CreateDb, student);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => roomService.SaveAsync(new Phong
        {
            MaPhong = "A1-999",
            MaToa = "A1",
            TenPhong = "Fake",
            Tang = 1,
            LoaiPhong = "Phòng 4 người",
            SoChoToiDa = 4,
            GiaPhong = 500000
        }, isNew: true));

        var registration = new DangKyKtxService(fixture.CreateDb, student);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            registration.SubmitAsync("SV2026002", null, 2, "2026-2027", "IDOR test"));
    }
}
