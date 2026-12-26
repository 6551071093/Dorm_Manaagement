using System.Data;
using Microsoft.EntityFrameworkCore;
using QuanLyKyTucXa.Infrastructure.Data.Context;
using QuanLyKyTucXa.Infrastructure.Security;

namespace QuanLyKyTucXa.Infrastructure.Services;

public sealed record PriceRow(
    int MaBangGia,
    string TenDichVu,
    string DonViTinh,
    decimal DonGia,
    DateOnly NgayApDung,
    bool TrangThai);

public sealed class PriceEdit
{
    public int? MaBangGia { get; set; }
    public string TenDichVu { get; set; } = "";
    public string DonViTinh { get; set; } = "";
    public decimal DonGia { get; set; }
    public DateOnly NgayApDung { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public bool TrangThai { get; set; } = true;
}

public sealed record TowerOption(string MaToa, string TenToa);

public sealed record RoomOption(string MaPhong, string MaToa, string TenPhong);

public sealed record UtilityReadingRow(
    int MaChiSo,
    string MaToa,
    string TenToa,
    string MaPhong,
    string TenPhong,
    int Thang,
    int Nam,
    int ChiSoDienDau,
    int ChiSoDienCuoi,
    int DienTieuThu,
    int ChiSoNuocDau,
    int ChiSoNuocCuoi,
    int NuocTieuThu,
    DateOnly NgayGhi,
    string? NguoiGhi);

public sealed class UtilityReadingEdit
{
    public int? MaChiSo { get; set; }
    public string MaPhong { get; set; } = "";
    public int Thang { get; set; } = DateTime.Today.Month;
    public int Nam { get; set; } = DateTime.Today.Year;
    public int ChiSoDienDau { get; set; }
    public int ChiSoDienCuoi { get; set; }
    public int ChiSoNuocDau { get; set; }
    public int ChiSoNuocCuoi { get; set; }
    public DateOnly NgayGhi { get; set; } = DateOnly.FromDateTime(DateTime.Today);
}

public sealed record UtilityPreviousClosing(int ChiSoDienCuoi, int ChiSoNuocCuoi, int Thang, int Nam);

public sealed record UtilityRates(decimal ElectricityPrice, decimal WaterPrice);

public sealed class DienNuocService(Func<AppDbContext> createDb, AuthSession? session = null)
{
    private const decimal MaxMoney = 9_999_999_999_999_999.99m;

    public async Task<List<PriceRow>> ListPricesAsync(bool activeOnly = false, string? keyword = null)
    {
        await using var db = createDb();
        await AuthPolicy.RequireAsync(db, session, AppPermission.Staff);

        var query = db.BangGia.AsNoTracking().AsQueryable();
        if (activeOnly) query = query.Where(x => x.TrangThai);
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var key = keyword.Trim();
            query = query.Where(x => x.TenDichVu.Contains(key) || x.DonViTinh.Contains(key));
        }

        return await query
            .OrderByDescending(x => x.TrangThai)
            .ThenBy(x => x.TenDichVu)
            .ThenByDescending(x => x.NgayApDung)
            .Select(x => new PriceRow(x.MaBangGia, x.TenDichVu, x.DonViTinh, x.DonGia, x.NgayApDung, x.TrangThai))
            .ToListAsync();
    }

    public async Task<PriceEdit> GetPriceAsync(int id)
    {
        await using var db = createDb();
        await AuthPolicy.RequireAsync(db, session, AppPermission.Staff);

        var row = await db.BangGia.AsNoTracking().SingleOrDefaultAsync(x => x.MaBangGia == id)
            ?? throw new InvalidOperationException("Biểu phí không còn tồn tại. Hãy làm mới danh sách.");

        return new PriceEdit
        {
            MaBangGia = row.MaBangGia,
            TenDichVu = row.TenDichVu,
            DonViTinh = row.DonViTinh,
            DonGia = row.DonGia,
            NgayApDung = row.NgayApDung,
            TrangThai = row.TrangThai
        };
    }

    public async Task<int> SavePriceAsync(PriceEdit value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var name = Required(value.TenDichVu, "Tên dịch vụ", 100);
        var unit = Required(value.DonViTinh, "Đơn vị tính", 30);
        if (value.DonGia <= 0 || value.DonGia > MaxMoney)
            throw new InvalidOperationException("Đơn giá phải lớn hơn 0.");
        if (value.NgayApDung < new DateOnly(2000, 1, 1))
            throw new InvalidOperationException("Ngày áp dụng không hợp lệ.");

        await using var db = createDb();
        await AuthPolicy.RequireAsync(db, session, AppPermission.ConfigureRooms);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        BangGium? entity;
        if (value.MaBangGia is int id)
        {
            entity = await db.BangGia.SingleOrDefaultAsync(x => x.MaBangGia == id)
                ?? throw new InvalidOperationException("Biểu phí không còn tồn tại.");
        }
        else
        {
            entity = new BangGium();
            db.BangGia.Add(entity);
        }

        entity.TenDichVu = name;
        entity.DonViTinh = unit;
        entity.DonGia = Math.Round(value.DonGia, 2, MidpointRounding.AwayFromZero);
        entity.NgayApDung = value.NgayApDung;
        entity.TrangThai = value.TrangThai;

        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return entity.MaBangGia;
    }

    public async Task TogglePriceStatusAsync(int id)
    {
        await using var db = createDb();
        await AuthPolicy.RequireAsync(db, session, AppPermission.ConfigureRooms);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        var entity = await db.BangGia.SingleOrDefaultAsync(x => x.MaBangGia == id)
            ?? throw new InvalidOperationException("Biểu phí không còn tồn tại.");

        entity.TrangThai = !entity.TrangThai;
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    public async Task<UtilityRates> GetActiveUtilityRatesAsync(DateOnly? referenceDate = null)
    {
        await using var db = createDb();
        await AuthPolicy.RequireAsync(db, session, AppPermission.Staff);
        return await ReadActiveUtilityRatesAsync(db, referenceDate);
    }

    internal static async Task<UtilityRates> ReadActiveUtilityRatesAsync(AppDbContext db, DateOnly? referenceDate = null)
    {
        var effectiveDate = referenceDate ?? DateOnly.FromDateTime(DateTime.Today);
        var activeRates = await db.BangGia.AsNoTracking()
            .Where(x => x.TrangThai && x.NgayApDung <= effectiveDate)
            .OrderByDescending(x => x.NgayApDung)
            .ThenByDescending(x => x.MaBangGia)
            .ToListAsync();

        static bool IsElectricExcluded(string name) =>
            name.Contains("xe điện", StringComparison.OrdinalIgnoreCase)
            || name.Contains("sạc", StringComparison.OrdinalIgnoreCase)
            || name.Contains("gửi xe", StringComparison.OrdinalIgnoreCase);

        static bool IsWaterExcluded(string name) =>
            name.Contains("uống", StringComparison.OrdinalIgnoreCase)
            || name.Contains("đóng bình", StringComparison.OrdinalIgnoreCase)
            || name.Contains("lọc", StringComparison.OrdinalIgnoreCase);

        var electricity = activeRates.FirstOrDefault(x =>
                string.Equals(x.DonViTinh.Trim(), "kWh", StringComparison.OrdinalIgnoreCase)
                && x.TenDichVu.Contains("điện", StringComparison.OrdinalIgnoreCase)
                && !IsElectricExcluded(x.TenDichVu))?.DonGia
            ?? activeRates.FirstOrDefault(x =>
                (x.TenDichVu.Contains("tiền điện", StringComparison.OrdinalIgnoreCase)
                    || x.TenDichVu.Contains("điện sinh hoạt", StringComparison.OrdinalIgnoreCase))
                && !IsElectricExcluded(x.TenDichVu))?.DonGia
            ?? 0m;

        var water = activeRates.FirstOrDefault(x =>
                (string.Equals(x.DonViTinh.Trim(), "m³", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(x.DonViTinh.Trim(), "m3", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(x.DonViTinh.Trim(), "khối", StringComparison.OrdinalIgnoreCase))
                && x.TenDichVu.Contains("nước", StringComparison.OrdinalIgnoreCase)
                && !IsWaterExcluded(x.TenDichVu))?.DonGia
            ?? activeRates.FirstOrDefault(x =>
                (x.TenDichVu.Contains("tiền nước", StringComparison.OrdinalIgnoreCase)
                    || x.TenDichVu.Contains("nước sinh hoạt", StringComparison.OrdinalIgnoreCase))
                && !IsWaterExcluded(x.TenDichVu))?.DonGia
            ?? 0m;

        return new UtilityRates(electricity, water);
    }

    public async Task<List<TowerOption>> GetTowersAsync()
    {
        await using var db = createDb();
        await AuthPolicy.RequireAsync(db, session, AppPermission.Staff);
        return await db.ToaNhas.AsNoTracking()
            .OrderBy(x => x.MaToa)
            .Select(x => new TowerOption(x.MaToa, x.TenToa))
            .ToListAsync();
    }

    public async Task<List<RoomOption>> GetRoomsAsync(string? maToa = null)
    {
        await using var db = createDb();
        await AuthPolicy.RequireAsync(db, session, AppPermission.Staff);
        var query = db.Phongs.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(maToa))
            query = query.Where(x => x.MaToa == maToa.Trim());

        return await query
            .OrderBy(x => x.MaToa)
            .ThenBy(x => x.MaPhong)
            .Select(x => new RoomOption(x.MaPhong, x.MaToa, x.TenPhong))
            .ToListAsync();
    }

    public async Task<List<UtilityReadingRow>> ListReadingsAsync(
        string? maToa = null,
        string? maPhong = null,
        int? thang = null,
        int? nam = null)
    {
        await using var db = createDb();
        await AuthPolicy.RequireAsync(db, session, AppPermission.Staff);

        var query = db.ChiSoDienNuocs.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(maToa))
        {
            var tower = maToa.Trim();
            query = query.Where(x => x.MaPhongNavigation.MaToa == tower);
        }
        if (!string.IsNullOrWhiteSpace(maPhong))
        {
            var room = maPhong.Trim();
            query = query.Where(x => x.MaPhong == room);
        }
        if (thang is int m) query = query.Where(x => x.Thang == m);
        if (nam is int y) query = query.Where(x => x.Nam == y);

        return await query
            .OrderByDescending(x => x.Nam)
            .ThenByDescending(x => x.Thang)
            .ThenBy(x => x.MaPhong)
            .Select(x => new UtilityReadingRow(
                x.MaChiSo,
                x.MaPhongNavigation.MaToa,
                x.MaPhongNavigation.MaToaNavigation.TenToa,
                x.MaPhong,
                x.MaPhongNavigation.TenPhong,
                x.Thang,
                x.Nam,
                x.ChiSoDienDau,
                x.ChiSoDienCuoi,
                x.ChiSoDienCuoi - x.ChiSoDienDau,
                x.ChiSoNuocDau,
                x.ChiSoNuocCuoi,
                x.ChiSoNuocCuoi - x.ChiSoNuocDau,
                x.NgayGhi,
                x.NguoiGhi))
            .ToListAsync();
    }

    public async Task<UtilityReadingEdit> GetReadingAsync(int id)
    {
        await using var db = createDb();
        await AuthPolicy.RequireAsync(db, session, AppPermission.Staff);

        var row = await db.ChiSoDienNuocs.AsNoTracking().SingleOrDefaultAsync(x => x.MaChiSo == id)
            ?? throw new InvalidOperationException("Chỉ số điện nước không còn tồn tại.");

        return new UtilityReadingEdit
        {
            MaChiSo = row.MaChiSo,
            MaPhong = row.MaPhong,
            Thang = row.Thang,
            Nam = row.Nam,
            ChiSoDienDau = row.ChiSoDienDau,
            ChiSoDienCuoi = row.ChiSoDienCuoi,
            ChiSoNuocDau = row.ChiSoNuocDau,
            ChiSoNuocCuoi = row.ChiSoNuocCuoi,
            NgayGhi = row.NgayGhi
        };
    }

    public async Task<UtilityPreviousClosing?> GetPreviousClosingAsync(string maPhong, int thang, int nam)
    {
        if (string.IsNullOrWhiteSpace(maPhong) || thang is < 1 or > 12 || nam < 2020)
            return null;

        await using var db = createDb();
        await AuthPolicy.RequireAsync(db, session, AppPermission.Staff);

        var room = maPhong.Trim();
        return await db.ChiSoDienNuocs.AsNoTracking()
            .Where(x => x.MaPhong == room && (x.Nam < nam || (x.Nam == nam && x.Thang < thang)))
            .OrderByDescending(x => x.Nam)
            .ThenByDescending(x => x.Thang)
            .Select(x => new UtilityPreviousClosing(x.ChiSoDienCuoi, x.ChiSoNuocCuoi, x.Thang, x.Nam))
            .FirstOrDefaultAsync();
    }

    public async Task<int> SaveReadingAsync(UtilityReadingEdit value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var roomId = Required(value.MaPhong, "Phòng", 20);
        if (value.Thang is < 1 or > 12)
            throw new InvalidOperationException("Tháng phải từ 1 đến 12.");
        if (value.Nam is < 2020 or > 2100)
            throw new InvalidOperationException("Năm ghi chỉ số phải từ 2020 trở lên.");
        if (value.ChiSoDienDau < 0 || value.ChiSoDienCuoi < 0 || value.ChiSoNuocDau < 0 || value.ChiSoNuocCuoi < 0)
            throw new InvalidOperationException("Chỉ số điện và nước không được âm.");
        if (value.ChiSoDienCuoi < value.ChiSoDienDau)
            throw new InvalidOperationException("Chỉ số điện cuối phải lớn hơn hoặc bằng chỉ số điện đầu.");
        if (value.ChiSoNuocCuoi < value.ChiSoNuocDau)
            throw new InvalidOperationException("Chỉ số nước cuối phải lớn hơn hoặc bằng chỉ số nước đầu.");

        await using var db = createDb();
        await AuthPolicy.RequireAsync(db, session, AppPermission.Staff);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        if (!await db.Phongs.AnyAsync(x => x.MaPhong == roomId))
            throw new InvalidOperationException("Phòng không còn tồn tại.");

        var duplicate = await db.ChiSoDienNuocs.AnyAsync(x =>
            x.MaPhong == roomId && x.Thang == value.Thang && x.Nam == value.Nam
            && (value.MaChiSo == null || x.MaChiSo != value.MaChiSo));
        if (duplicate)
            throw new InvalidOperationException($"Phòng {roomId} đã chốt chỉ số cho kỳ {value.Thang:D2}/{value.Nam}.");

        ChiSoDienNuoc entity;
        if (value.MaChiSo is int id)
        {
            entity = await db.ChiSoDienNuocs.SingleOrDefaultAsync(x => x.MaChiSo == id)
                ?? throw new InvalidOperationException("Bản ghi chỉ số không còn tồn tại.");

            var hasPaidInvoice = await db.HoaDons.AnyAsync(h =>
                h.MaPhong == entity.MaPhong && h.Thang == entity.Thang && h.Nam == entity.Nam
                && h.TrangThai != "Hủy"
                && (h.TrangThai == "Đã thanh toán" || h.ThanhToans.Any()));
            if (hasPaidInvoice)
                throw new InvalidOperationException("Không thể sửa chỉ số vì phòng đã có hóa đơn phát sinh thanh toán trong kỳ này.");
        }
        else
        {
            entity = new ChiSoDienNuoc();
            db.ChiSoDienNuocs.Add(entity);
        }

        var recorder = string.IsNullOrWhiteSpace(session?.FullName) ? session?.Username : session.FullName.Trim();
        if (recorder?.Length > 100) recorder = recorder[..100];

        entity.MaPhong = roomId;
        entity.Thang = value.Thang;
        entity.Nam = value.Nam;
        entity.ChiSoDienDau = value.ChiSoDienDau;
        entity.ChiSoDienCuoi = value.ChiSoDienCuoi;
        entity.ChiSoNuocDau = value.ChiSoNuocDau;
        entity.ChiSoNuocCuoi = value.ChiSoNuocCuoi;
        entity.NgayGhi = value.NgayGhi;
        entity.NguoiGhi = recorder;

        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return entity.MaChiSo;
    }

    public async Task DeleteReadingAsync(int id)
    {
        await using var db = createDb();
        await AuthPolicy.RequireAsync(db, session, AppPermission.Staff);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        var entity = await db.ChiSoDienNuocs.SingleOrDefaultAsync(x => x.MaChiSo == id)
            ?? throw new InvalidOperationException("Bản ghi chỉ số không còn tồn tại.");

        var hasInvoice = await db.HoaDons.AnyAsync(h =>
            h.MaPhong == entity.MaPhong && h.Thang == entity.Thang && h.Nam == entity.Nam && h.TrangThai != "Hủy");
        if (hasInvoice)
            throw new InvalidOperationException("Không thể xóa chỉ số đã lập hóa đơn trong kỳ.");

        db.ChiSoDienNuocs.Remove(entity);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    private static string Required(string? text, string label, int maxLength)
    {
        var value = (text ?? "").Trim();
        if (value.Length == 0 || value.Length > maxLength)
            throw new InvalidOperationException($"{label} phải có từ 1 đến {maxLength} ký tự.");
        return value;
    }
}
