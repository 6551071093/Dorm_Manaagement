using Microsoft.EntityFrameworkCore;
using QuanLyKyTucXa.Infrastructure.Data.Context;
using QuanLyKyTucXa.Infrastructure.Security;

namespace QuanLyKyTucXa.Infrastructure.Services;

public sealed record IncidentListRow(
    int MaSuCo,
    string MaPhong,
    string TenToa,
    string? MaSv,
    string? TenSinhVien,
    string TieuDe,
    string MoTa,
    string MucDoUuTien,
    DateTime NgayBao,
    DateTime? NgayXuLy,
    string TrangThai,
    string? NguoiXuLy,
    decimal ChiPhiSuaChua);

public sealed record IncidentStats(
    int TongSuCo,
    int MoiTiepNhan,
    int DangXuLy,
    int DaGiaiQuyet,
    decimal TongChiPhi);

public sealed record IncidentRoomOption(string MaPhong, string Display);

public sealed record IncidentStudentOption(string? MaSv, string Display);

public sealed record IncidentCreateInput(
    string MaPhong,
    string? MaSv,
    string TieuDe,
    string MoTa,
    string MucDoUuTien);

public sealed record IncidentUpdateInput(
    int MaSuCo,
    string MucDoUuTien,
    string TrangThai,
    string? NguoiXuLy,
    decimal ChiPhiSuaChua,
    DateTime? NgayXuLy);

/// <summary>
/// Dịch vụ tiếp nhận, lọc, xử lý sự cố và ghi nhận chi phí sửa chữa cơ sở vật chất.
/// </summary>
public sealed class SuCoService(Func<AppDbContext> createDb, AuthSession? session)
{
    public static readonly string[] PriorityOptions = ["Thấp", "Bình thường", "Khẩn cấp"];
    public static readonly string[] StatusOptions = ["Mới tiếp nhận", "Đang xử lý", "Đã giải quyết", "Hủy"];

    public async Task<(List<IncidentListRow> Rows, IncidentStats Stats)> SearchAsync(
        string? trangThai = null,
        string? mucDoUuTien = null,
        string? keyword = null)
    {
        await using var db = createDb();
        await AuthPolicy.RequireAsync(db, session, AppPermission.Staff);

        var query = db.SuCos.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(trangThai) && trangThai != "Tất cả")
            query = query.Where(x => x.TrangThai == trangThai);

        if (!string.IsNullOrWhiteSpace(mucDoUuTien) && mucDoUuTien != "Tất cả")
            query = query.Where(x => x.MucDoUuTien == mucDoUuTien);

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var key = keyword.Trim();
            query = query.Where(x =>
                x.MaPhong.Contains(key) ||
                x.TieuDe.Contains(key) ||
                x.MoTa.Contains(key) ||
                (x.MaSv != null && x.MaSv.Contains(key)) ||
                (x.MaSvNavigation != null && x.MaSvNavigation.HoTen.Contains(key)) ||
                (x.NguoiXuLy != null && x.NguoiXuLy.Contains(key)));
        }

        var rows = await query
            .OrderByDescending(x => x.NgayBao)
            .ThenByDescending(x => x.MaSuCo)
            .Select(x => new IncidentListRow(
                x.MaSuCo,
                x.MaPhong,
                x.MaPhongNavigation.MaToaNavigation.TenToa,
                x.MaSv,
                x.MaSvNavigation != null ? x.MaSvNavigation.HoTen : null,
                x.TieuDe,
                x.MoTa,
                x.MucDoUuTien,
                x.NgayBao,
                x.NgayXuLy,
                x.TrangThai,
                x.NguoiXuLy,
                x.ChiPhiSuaChua))
            .ToListAsync();

        var stats = new IncidentStats(
            rows.Count,
            rows.Count(x => x.TrangThai == "Mới tiếp nhận"),
            rows.Count(x => x.TrangThai == "Đang xử lý"),
            rows.Count(x => x.TrangThai == "Đã giải quyết"),
            rows.Where(x => x.TrangThai != "Hủy").Sum(x => x.ChiPhiSuaChua));

        return (rows, stats);
    }

    public async Task<List<IncidentRoomOption>> GetRoomsAsync()
    {
        await using var db = createDb();
        await AuthPolicy.RequireAsync(db, session, AppPermission.Staff);

        return await db.Phongs.AsNoTracking()
            .OrderBy(x => x.MaToa)
            .ThenBy(x => x.Tang)
            .ThenBy(x => x.MaPhong)
            .Select(x => new IncidentRoomOption(x.MaPhong, $"{x.MaPhong} - {x.TenPhong} ({x.MaToaNavigation.TenToa})"))
            .ToListAsync();
    }

    public async Task<List<IncidentStudentOption>> GetStudentsInRoomAsync(string maPhong)
    {
        await using var db = createDb();
        await AuthPolicy.RequireAsync(db, session, AppPermission.Staff);

        var students = await db.HopDongs.AsNoTracking()
            .Where(x => x.TrangThai == "Hiệu lực" && x.MaGiuongNavigation.MaPhong == maPhong)
            .OrderBy(x => x.MaSv)
            .Select(x => new IncidentStudentOption(x.MaSv, $"{x.MaSv} - {x.MaSvNavigation.HoTen}"))
            .ToListAsync();

        students.Insert(0, new IncidentStudentOption(null, "(Không gắn sinh viên cụ thể)"));
        return students;
    }

    public async Task<int> CreateAsync(IncidentCreateInput input)
    {
        var maPhong = (input.MaPhong ?? "").Trim();
        var tieuDe = (input.TieuDe ?? "").Trim();
        var moTa = (input.MoTa ?? "").Trim();
        var priority = (input.MucDoUuTien ?? "").Trim();
        var maSv = string.IsNullOrWhiteSpace(input.MaSv) ? null : input.MaSv.Trim();

        if (string.IsNullOrEmpty(maPhong))
            throw new InvalidOperationException("Vui lòng chọn phòng xảy ra sự cố.");
        if (tieuDe.Length is < 1 or > 200)
            throw new InvalidOperationException("Tiêu đề sự cố phải từ 1 đến 200 ký tự.");
        if (moTa.Length is < 1 or > 4000)
            throw new InvalidOperationException("Mô tả chi tiết phải từ 1 đến 4000 ký tự.");
        if (!PriorityOptions.Contains(priority))
            throw new InvalidOperationException("Mức độ ưu tiên không hợp lệ.");

        await using var db = createDb();
        await AuthPolicy.RequireAsync(db, session, AppPermission.Staff);

        if (!await db.Phongs.AnyAsync(x => x.MaPhong == maPhong))
            throw new InvalidOperationException("Phòng đã chọn không tồn tại trong hệ thống.");

        if (maSv is not null && !await db.SinhViens.AnyAsync(x => x.MaSv == maSv))
            throw new InvalidOperationException("Sinh viên đã chọn không tồn tại.");

        var entity = new SuCo
        {
            MaPhong = maPhong,
            MaSv = maSv,
            TieuDe = tieuDe,
            MoTa = moTa,
            MucDoUuTien = priority,
            NgayBao = DateTime.Now,
            TrangThai = "Mới tiếp nhận",
            ChiPhiSuaChua = 0m
        };

        db.SuCos.Add(entity);
        await db.SaveChangesAsync();
        return entity.MaSuCo;
    }

    public async Task UpdateHandlingAsync(IncidentUpdateInput input)
    {
        var priority = (input.MucDoUuTien ?? "").Trim();
        var status = (input.TrangThai ?? "").Trim();
        var handler = string.IsNullOrWhiteSpace(input.NguoiXuLy) ? null : input.NguoiXuLy.Trim();

        if (!PriorityOptions.Contains(priority))
            throw new InvalidOperationException("Mức độ ưu tiên không hợp lệ.");
        if (!StatusOptions.Contains(status))
            throw new InvalidOperationException("Trạng thái xử lý không hợp lệ.");
        if (handler?.Length > 100)
            throw new InvalidOperationException("Tên người xử lý tối đa 100 ký tự.");
        if (input.ChiPhiSuaChua < 0)
            throw new InvalidOperationException("Chi phí sửa chữa không được âm.");
        if (status is "Đang xử lý" or "Đã giải quyết" && string.IsNullOrWhiteSpace(handler))
            throw new InvalidOperationException("Vui lòng nhập tên người phụ trách xử lý.");

        await using var db = createDb();
        await AuthPolicy.RequireAsync(db, session, AppPermission.Staff);

        var entity = await db.SuCos.SingleOrDefaultAsync(x => x.MaSuCo == input.MaSuCo)
            ?? throw new InvalidOperationException("Sự cố không còn tồn tại trong hệ thống.");

        entity.MucDoUuTien = priority;
        entity.TrangThai = status;
        entity.NguoiXuLy = handler;
        entity.ChiPhiSuaChua = input.ChiPhiSuaChua;
        entity.NgayXuLy = status switch
        {
            "Mới tiếp nhận" => null,
            "Đã giải quyết" or "Hủy" => input.NgayXuLy ?? entity.NgayXuLy ?? DateTime.Now,
            _ => input.NgayXuLy ?? entity.NgayXuLy
        };

        await db.SaveChangesAsync();
    }

    public async Task DeleteAsync(int maSuCo)
    {
        await using var db = createDb();
        await AuthPolicy.RequireAsync(db, session, AppPermission.ConfigureRooms);

        var entity = await db.SuCos.SingleOrDefaultAsync(x => x.MaSuCo == maSuCo)
            ?? throw new InvalidOperationException("Sự cố không còn tồn tại.");

        db.SuCos.Remove(entity);
        await db.SaveChangesAsync();
    }
}
