using System.Data;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using QuanLyKyTucXa.Application.Interfaces;
using QuanLyKyTucXa.Infrastructure.Data.Context;
using QuanLyKyTucXa.Infrastructure.Security;

namespace QuanLyKyTucXa.Infrastructure.Services;

public sealed class NguoiDungService(Func<AppDbContext> createDb, AuthSession session) : INguoiDungService
{
    public async Task ToggleLockAsync(int id)
    {
        var user = await GetAsync(id);
        user.Enabled = !user.Enabled;
        await SaveAsync(user);
    }

    public async Task<List<UserAccountRow>> ListAsync()
    {
        await using var db = createDb();
        await AuthPolicy.RequireAsync(db, session, AppPermission.ManageUsers);
        var rows = await db.NguoiDungs.AsNoTracking().OrderBy(x => x.TenDangNhap)
            .Select(x => new UserAccountRow(x.MaNguoiDung, x.TenDangNhap, x.HoTen, x.VaiTro, x.TrangThai, x.LanDangNhapCuoi)).ToListAsync();
        await db.Database.OpenConnectionAsync();
        await using (var check = db.Database.GetDbConnection().CreateCommand())
        {
            check.CommandText = "SELECT CASE WHEN OBJECT_ID(N'dbo.TaiKhoanDangNhap', N'U') IS NOT NULL THEN 1 ELSE 0 END";
            if (Convert.ToInt32(await check.ExecuteScalarAsync()) != 1)
                throw new InvalidOperationException("Database chưa có bảng dbo.TaiKhoanDangNhap. Hãy chạy script database/scripts/01_CreateDatabase_Tables.sql trên QuanLyKTXDB.");
        }
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = "SELECT MaNguoiDung, SoLanSai, BiKhoa FROM dbo.TaiKhoanDangNhap";
        var states = new Dictionary<int, (int Count, bool Locked)>();
        await using (var reader = await command.ExecuteReaderAsync())
            while (await reader.ReadAsync()) states[reader.GetInt32(0)] = (reader.GetInt32(1), reader.GetBoolean(2));
        return rows.Select(row => states.TryGetValue(row.Id, out var state)
            ? row with { FailedAttempts = state.Count, LoginLocked = state.Locked } : row).ToList();
    }

    public async Task<UserAccountEdit> GetAsync(int id)
    {
        await using var db = createDb();
        await AuthPolicy.RequireAsync(db, session, AppPermission.ManageUsers);
        var user = await db.NguoiDungs.AsNoTracking().SingleOrDefaultAsync(x => x.MaNguoiDung == id)
            ?? throw new InvalidOperationException("Tài khoản không còn tồn tại.");
        var studentId = await db.SinhViens.Where(x => x.MaNguoiDung == id).OrderBy(x => x.MaSv).Select(x => x.MaSv).FirstOrDefaultAsync();
        return new UserAccountEdit { Id = id, Username = user.TenDangNhap, FullName = user.HoTen, Email = user.Email, Role = user.VaiTro, Enabled = user.TrangThai, StudentId = studentId };
    }

    public async Task<List<StudentAccountChoice>> StudentChoicesAsync(int? userId)
    {
        await using var db = createDb();
        await AuthPolicy.RequireAsync(db, session, AppPermission.ManageUsers);
        return await db.SinhViens.AsNoTracking().Where(x => x.MaNguoiDung == null || (userId != null && x.MaNguoiDung == userId))
            .OrderBy(x => x.MaSv).Select(x => new StudentAccountChoice(x.MaSv, x.HoTen)).ToListAsync();
    }

    public async Task SaveAsync(UserAccountEdit value)
    {
        value.Username = AccountValidation.Username(value.Username);
        value.FullName = AccountValidation.FullName(value.FullName);
        value.Email = string.IsNullOrWhiteSpace(value.Email) ? null : AccountValidation.Email(value.Email);
        if (value.Role == "SinhVien" && value.Email is null && value.Id is null) throw new InvalidOperationException("Tài khoản Sinh viên cần email đang sử dụng để nhận OTP.");
        if (value.Role is not ("Admin" or "NhanVien" or "SinhVien")) throw new InvalidOperationException("Vai trò không hợp lệ.");
        if (value.Id is null || !string.IsNullOrEmpty(value.NewPassword)) PasswordHash.ValidateNew(value.NewPassword ?? "");
        var passwordHash = string.IsNullOrEmpty(value.NewPassword) ? null : await Task.Run(() => PasswordHash.Create(value.NewPassword));
        await using var db = createDb();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        await AuthPolicy.RequireAsync(db, session, AppPermission.ManageUsers);
        var user = value.Id is null ? null : await db.NguoiDungs.SingleOrDefaultAsync(x => x.MaNguoiDung == value.Id);
        if (value.Id is not null && user is null) throw new InvalidOperationException("Tài khoản không còn tồn tại.");
        if (user is not null && user.TenDangNhap != value.Username) throw new InvalidOperationException("Không đổi tên đăng nhập của tài khoản đã tạo.");
        if (user?.MaNguoiDung == session.UserId && (!value.Enabled || value.Role != session.Role))
            throw new InvalidOperationException("Không thể khóa hoặc đổi vai trò của chính tài khoản đang đăng nhập.");
        if (user?.VaiTro == "Admin" && user.TrangThai && (!value.Enabled || value.Role != "Admin")
            && await db.NguoiDungs.CountAsync(x => x.VaiTro == "Admin" && x.TrangThai) <= 1)
            throw new InvalidOperationException("Phải giữ lại ít nhất một tài khoản Admin đang hoạt động.");
        if (await db.NguoiDungs.AnyAsync(x => x.TenDangNhap == value.Username && (value.Id == null || x.MaNguoiDung != value.Id)))
            throw new InvalidOperationException("Tên đăng nhập đã tồn tại.");
        if (value.Email is not null && await db.NguoiDungs.AnyAsync(x => x.Email == value.Email && (value.Id == null || x.MaNguoiDung != value.Id)))
            throw new InvalidOperationException("Email đã được dùng cho tài khoản khác.");
        SinhVien? student = null;
        if (value.Role == "SinhVien")
        {
            student = await db.SinhViens.SingleOrDefaultAsync(x => x.MaSv == value.StudentId)
                ?? throw new InvalidOperationException("Tài khoản Sinh viên phải chọn một hồ sơ sinh viên.");
            if (student.MaNguoiDung is not null && student.MaNguoiDung != value.Id)
                throw new InvalidOperationException("Hồ sơ này đã liên kết với tài khoản khác.");
        }
        if (user is null)
        {
            user = new NguoiDung { TenDangNhap = value.Username, NgayTao = DateTime.Now, MatKhauHash = passwordHash! };
            db.NguoiDungs.Add(user);
        }
        var emailChanged = !string.Equals(user.Email, value.Email, StringComparison.OrdinalIgnoreCase);
        user.HoTen = value.FullName; user.Email = value.Email; user.VaiTro = value.Role; user.TrangThai = value.Enabled;
        if (passwordHash is not null) user.MatKhauHash = passwordHash;
        if (value.Id is not null)
        {
            var oldLinks = await db.SinhViens.Where(x => x.MaNguoiDung == value.Id).ToListAsync();
            foreach (var old in oldLinks) old.MaNguoiDung = null;
        }
        await db.SaveChangesAsync();
        if (student is not null) { student.MaNguoiDung = user.MaNguoiDung; await db.SaveChangesAsync(); }
        // Admin đặt lại mật khẩu sẽ thu hồi mã khôi phục cũ của tài khoản đó.
        if (value.Id is not null && passwordHash is not null)
            await db.Database.ExecuteSqlInterpolatedAsync($"IF OBJECT_ID(N'dbo.TaiKhoanKhoiPhuc', N'U') IS NOT NULL DELETE FROM dbo.TaiKhoanKhoiPhuc WHERE MaNguoiDung = {user.MaNguoiDung}");
        if (value.Id is not null && (passwordHash is not null || emailChanged))
            await db.Database.ExecuteSqlInterpolatedAsync($"IF OBJECT_ID(N'dbo.TaiKhoanOtp',N'U') IS NOT NULL DELETE dbo.TaiKhoanOtp WHERE MaNguoiDung={user.MaNguoiDung}");
        // Admin mở khóa/kích hoạt sẽ xóa bộ đếm sai; lần đăng nhập tiếp theo bắt đầu từ 0.
        if (value.Enabled)
            await db.Database.ExecuteSqlInterpolatedAsync($"IF OBJECT_ID(N'dbo.TaiKhoanDangNhap', N'U') IS NOT NULL DELETE FROM dbo.TaiKhoanDangNhap WHERE MaNguoiDung = {user.MaNguoiDung}");
        await tx.CommitAsync();
        if (value.Enabled)
            AuthService.ClearLoginAttempts(user.TenDangNhap);
    }
}
