using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using QuanLyKyTucXa.Infrastructure.AdoNet;
using QuanLyKyTucXa.Infrastructure.Data.Context;
using QuanLyKyTucXa.Infrastructure.Security;

namespace QuanLyKyTucXa.Infrastructure.Services;

public sealed record DashboardAnalyticsData(
    DashboardSummaryRow Summary,
    List<MonthlyRevenueRow> MonthlyRevenue,
    List<TowerOccupancyRow> TowerOccupancy,
    List<IncidentCostByMonthRow> IncidentCosts);

public sealed record ReportTowerOption(string MaToa, string Display);

public sealed record InvoiceDebtReportRow(
    string MaHoaDon,
    string MaSv,
    string TenSinhVien,
    string SoDienThoai,
    string MaPhong,
    string MaToa,
    int Thang,
    int Nam,
    decimal TongTien,
    decimal DaThanhToan,
    decimal ConNo,
    DateOnly HanThanhToan,
    string TrangThai);

public sealed record RoomStatusReportRow(
    string MaToa,
    string TenToa,
    string MaPhong,
    string TenPhong,
    int Tang,
    string LoaiPhong,
    int SoChoToiDa,
    int SoNguoiHienTai,
    int SoChoTrong,
    decimal GiaPhong,
    decimal TyLeLapDay,
    string TrangThai);

public sealed record UtilityReportRow(
    string MaPhong,
    string TenPhong,
    string MaToa,
    int Thang,
    int Nam,
    int ChiSoDienDau,
    int ChiSoDienCuoi,
    int SoDienTieuThu,
    int ChiSoNuocDau,
    int ChiSoNuocCuoi,
    int SoNuocTieuThu,
    DateOnly NgayGhi,
    string? NguoiGhi);

public sealed record IncidentCostReportRow(
    int MaSuCo,
    string MaPhong,
    string TenToa,
    string? MaSv,
    string? TenSinhVien,
    string TieuDe,
    string MucDoUuTien,
    DateTime NgayBao,
    DateTime? NgayXuLy,
    string TrangThai,
    string? NguoiXuLy,
    decimal ChiPhiSuaChua);

public sealed record InvoicePrintLine(
    string LoaiTien,
    decimal SoLuong,
    decimal DonGia,
    decimal ThanhTien,
    string? GhiChu);

public sealed record InvoicePrintData(
    string MaHoaDon,
    string MaHopDong,
    string MaSv,
    string TenSinhVien,
    string Lop,
    string Khoa,
    string MaPhong,
    string TenPhong,
    string TenToa,
    int Thang,
    int Nam,
    DateTime NgayLap,
    DateOnly HanThanhToan,
    string TrangThai,
    decimal TongTien,
    decimal DaThanhToan,
    decimal ConNo,
    string? GhiChu,
    List<InvoicePrintLine> Lines);

/// <summary>
/// Dịch vụ thống kê Dashboard và Báo cáo kết hợp ADO.NET thuần (Stored Procedure) và EF Core.
/// </summary>
public sealed class ThongKeService(
    Func<AppDbContext> createDb,
    string connectionString,
    AuthSession? session)
{
    private readonly AdoBaoCaoRepository _adoRepo = new(connectionString);

    public async Task<List<int>> GetAvailableYearsAsync()
    {
        await using var db = createDb();
        await AuthPolicy.RequireAsync(db, session, AppPermission.ViewReports);

        var years = new HashSet<int> { DateTime.Now.Year };
        foreach (var y in await db.HoaDons.AsNoTracking().Select(x => x.Nam).Distinct().ToListAsync())
            years.Add(y);
        foreach (var y in await db.ThanhToans.AsNoTracking().Select(x => x.NgayThanhToan.Year).Distinct().ToListAsync())
            years.Add(y);
        foreach (var y in await db.SuCos.AsNoTracking().Select(x => x.NgayBao.Year).Distinct().ToListAsync())
            years.Add(y);

        return years.OrderByDescending(x => x).ToList();
    }

    public async Task<List<ReportTowerOption>> GetTowersAsync()
    {
        await using var db = createDb();
        await AuthPolicy.RequireAsync(db, session, AppPermission.ViewReports);

        var items = await db.ToaNhas.AsNoTracking()
            .OrderBy(x => x.MaToa)
            .Select(x => new ReportTowerOption(x.MaToa, $"{x.MaToa} - {x.TenToa}"))
            .ToListAsync();
        items.Insert(0, new ReportTowerOption("", "Tất cả tòa nhà"));
        return items;
    }

    public async Task<DashboardAnalyticsData> GetDashboardAnalyticsAsync(int year)
    {
        await using var db = createDb();
        await AuthPolicy.RequireAsync(db, session, AppPermission.ViewReports);

        var summary = await _adoRepo.GetDashboardSummaryAsync();
        var revenue = await _adoRepo.GetMonthlyRevenueAsync(year);
        var occupancy = await _adoRepo.GetTowerOccupancyAsync();
        var incidentCosts = await _adoRepo.GetIncidentCostByMonthAsync(year);

        return new DashboardAnalyticsData(summary, revenue, occupancy, incidentCosts);
    }

    public async Task<List<InvoiceDebtReportRow>> GetInvoiceDebtReportAsync(
        int? month,
        int? year,
        string? maToa,
        string? keyword)
    {
        await using var db = createDb();
        await AuthPolicy.RequireAsync(db, session, AppPermission.ViewReports);

        var query = db.VwCongNoHoaDons.AsNoTracking().AsQueryable();
        if (month is > 0) query = query.Where(x => x.Thang == month.Value);
        if (year is > 0) query = query.Where(x => x.Nam == year.Value);
        if (!string.IsNullOrWhiteSpace(maToa)) query = query.Where(x => x.MaToa == maToa);
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var key = keyword.Trim();
            query = query.Where(x =>
                x.MaHoaDon.Contains(key) ||
                x.MaSv.Contains(key) ||
                x.TenSinhVien.Contains(key) ||
                x.MaPhong.Contains(key));
        }

        return await query
            .OrderByDescending(x => x.Nam)
            .ThenByDescending(x => x.Thang)
            .ThenBy(x => x.MaPhong)
            .Select(x => new InvoiceDebtReportRow(
                x.MaHoaDon,
                x.MaSv,
                x.TenSinhVien,
                x.SoDienThoai,
                x.MaPhong,
                x.MaToa,
                x.Thang,
                x.Nam,
                x.TongTien,
                x.DaThanhToan,
                x.ConNo ?? 0m,
                x.HanThanhToan,
                x.TrangThai))
            .ToListAsync();
    }

    public async Task<List<OverdueInvoiceRow>> GetOverdueInvoicesAdoAsync(
        int? month,
        int? year,
        string? maToa,
        string? keyword)
    {
        await using var db = createDb();
        await AuthPolicy.RequireAsync(db, session, AppPermission.ViewReports);

        var rows = await _adoRepo.GetOverdueInvoicesAsync(month is > 0 ? month : null, year is > 0 ? year : null);

        IEnumerable<OverdueInvoiceRow> filtered = rows;
        if (!string.IsNullOrWhiteSpace(maToa))
        {
            var towerCode = maToa.Trim();
            filtered = filtered.Where(x => string.Equals(x.MaToa, towerCode, StringComparison.OrdinalIgnoreCase));
        }
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var key = keyword.Trim();
            filtered = filtered.Where(x =>
                x.MaHoaDon.Contains(key, StringComparison.OrdinalIgnoreCase) ||
                x.MaSv.Contains(key, StringComparison.OrdinalIgnoreCase) ||
                x.TenSinhVien.Contains(key, StringComparison.OrdinalIgnoreCase) ||
                x.MaPhong.Contains(key, StringComparison.OrdinalIgnoreCase));
        }

        return filtered.ToList();
    }

    public async Task<List<RoomStatusReportRow>> GetRoomStatusReportAsync(string? maToa, string? keyword)
    {
        await using var db = createDb();
        await AuthPolicy.RequireAsync(db, session, AppPermission.ViewReports);

        var query = db.VwTinhTrangPhongKtxes.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(maToa)) query = query.Where(x => x.MaToa == maToa);
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var key = keyword.Trim();
            query = query.Where(x =>
                x.MaPhong.Contains(key) ||
                x.TenPhong.Contains(key) ||
                x.TenToa.Contains(key) ||
                x.TrangThai.Contains(key));
        }

        return await query
            .OrderBy(x => x.MaToa)
            .ThenBy(x => x.Tang)
            .ThenBy(x => x.MaPhong)
            .Select(x => new RoomStatusReportRow(
                x.MaToa,
                x.TenToa,
                x.MaPhong,
                x.TenPhong,
                x.Tang,
                x.LoaiPhong,
                x.SoChoToiDa,
                x.SoNguoiHienTai,
                x.SoChoTrong ?? 0,
                x.GiaPhong,
                x.TyLeLapDay ?? 0m,
                x.TrangThai))
            .ToListAsync();
    }

    public async Task<List<UtilityReportRow>> GetUtilityReportAsync(
        int? month,
        int? year,
        string? maToa,
        string? keyword)
    {
        await using var db = createDb();
        await AuthPolicy.RequireAsync(db, session, AppPermission.ViewReports);

        var query = db.VwBaoCaoDienNuocs.AsNoTracking().AsQueryable();
        if (month is > 0) query = query.Where(x => x.Thang == month.Value);
        if (year is > 0) query = query.Where(x => x.Nam == year.Value);
        if (!string.IsNullOrWhiteSpace(maToa)) query = query.Where(x => x.MaToa == maToa);
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var key = keyword.Trim();
            query = query.Where(x =>
                x.MaPhong.Contains(key) ||
                x.TenPhong.Contains(key) ||
                (x.NguoiGhi != null && x.NguoiGhi.Contains(key)));
        }

        return await query
            .OrderByDescending(x => x.Nam)
            .ThenByDescending(x => x.Thang)
            .ThenBy(x => x.MaPhong)
            .Select(x => new UtilityReportRow(
                x.MaPhong,
                x.TenPhong,
                x.MaToa,
                x.Thang,
                x.Nam,
                x.ChiSoDienDau,
                x.ChiSoDienCuoi,
                x.SoDienTieuThu ?? 0,
                x.ChiSoNuocDau,
                x.ChiSoNuocCuoi,
                x.SoNuocTieuThu ?? 0,
                x.NgayGhi,
                x.NguoiGhi))
            .ToListAsync();
    }

    public async Task<List<IncidentCostReportRow>> GetIncidentCostReportAsync(
        int? month,
        int? year,
        string? maToa,
        string? keyword)
    {
        await using var db = createDb();
        await AuthPolicy.RequireAsync(db, session, AppPermission.ViewReports);

        var query = db.SuCos.AsNoTracking().AsQueryable();
        if (month is > 0) query = query.Where(x => x.NgayBao.Month == month.Value);
        if (year is > 0) query = query.Where(x => x.NgayBao.Year == year.Value);
        if (!string.IsNullOrWhiteSpace(maToa)) query = query.Where(x => x.MaPhongNavigation.MaToa == maToa);
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var key = keyword.Trim();
            query = query.Where(x =>
                x.MaPhong.Contains(key) ||
                x.TieuDe.Contains(key) ||
                (x.NguoiXuLy != null && x.NguoiXuLy.Contains(key)) ||
                (x.MaSv != null && x.MaSv.Contains(key)));
        }

        return await query
            .OrderByDescending(x => x.NgayBao)
            .Select(x => new IncidentCostReportRow(
                x.MaSuCo,
                x.MaPhong,
                x.MaPhongNavigation.MaToaNavigation.TenToa,
                x.MaSv,
                x.MaSvNavigation != null ? x.MaSvNavigation.HoTen : null,
                x.TieuDe,
                x.MucDoUuTien,
                x.NgayBao,
                x.NgayXuLy,
                x.TrangThai,
                x.NguoiXuLy,
                x.ChiPhiSuaChua))
            .ToListAsync();
    }

    public async Task<InvoicePrintData> GetInvoicePrintDataAsync(string maHoaDon)
    {
        await using var db = createDb();
        await AuthPolicy.RequireAsync(db, session, AppPermission.ViewReports);

        var invoice = await db.HoaDons.AsNoTracking()
            .Where(x => x.MaHoaDon == maHoaDon)
            .Select(x => new
            {
                x.MaHoaDon,
                x.MaHopDong,
                x.MaSv,
                TenSinhVien = x.MaSvNavigation.HoTen,
                Lop = x.MaSvNavigation.Lop,
                Khoa = x.MaSvNavigation.Khoa,
                x.MaPhong,
                TenPhong = x.MaPhongNavigation.TenPhong,
                TenToa = x.MaPhongNavigation.MaToaNavigation.TenToa,
                x.Thang,
                x.Nam,
                x.NgayLap,
                x.HanThanhToan,
                x.TrangThai,
                x.TongTien,
                DaThanhToan = x.ThanhToans.Sum(t => (decimal?)t.SoTien) ?? 0m,
                x.GhiChu,
                Lines = x.ChiTietHoaDons
                    .OrderBy(c => c.MaChiTiet)
                    .Select(c => new InvoicePrintLine(c.LoaiTien, c.SoLuong, c.DonGia, c.ThanhTien, c.GhiChu))
                    .ToList()
            })
            .SingleOrDefaultAsync()
            ?? throw new InvalidOperationException($"Không tìm thấy hóa đơn {maHoaDon}.");

        var conNo = Math.Max(0m, invoice.TongTien - invoice.DaThanhToan);
        return new InvoicePrintData(
            invoice.MaHoaDon,
            invoice.MaHopDong,
            invoice.MaSv,
            invoice.TenSinhVien,
            invoice.Lop,
            invoice.Khoa,
            invoice.MaPhong,
            invoice.TenPhong,
            invoice.TenToa,
            invoice.Thang,
            invoice.Nam,
            invoice.NgayLap,
            invoice.HanThanhToan,
            invoice.TrangThai,
            invoice.TongTien,
            invoice.DaThanhToan,
            conNo,
            invoice.GhiChu,
            invoice.Lines);
    }

    public static Task ExportTableToExcelAsync(
        string filePath,
        string title,
        string[] headers,
        IReadOnlyList<string[]> rows,
        IProgress<int>? progress = null)
    {
        return Task.Run(() =>
        {
            using var workbook = new XLWorkbook();
            var sheet = workbook.Worksheets.Add("BaoCao");

            sheet.Cell(1, 1).Value = title;
            sheet.Cell(1, 1).Style.Font.Bold = true;
            sheet.Cell(1, 1).Style.Font.FontSize = 14;
            sheet.Cell(2, 1).Value = $"Ngày xuất: {DateTime.Now:dd/MM/yyyy HH:mm}";
            sheet.Cell(2, 1).Style.Font.Italic = true;

            const int headerRow = 4;
            for (var c = 0; c < headers.Length; c++)
            {
                var cell = sheet.Cell(headerRow, c + 1);
                cell.Value = headers[c];
                cell.Style.Font.Bold = true;
                cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#E8EEF7");
                cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            }

            var total = Math.Max(1, rows.Count);
            for (var r = 0; r < rows.Count; r++)
            {
                var rowValues = rows[r];
                var excelRow = headerRow + 1 + r;
                for (var c = 0; c < headers.Length && c < rowValues.Length; c++)
                {
                    var cell = sheet.Cell(excelRow, c + 1);
                    cell.Value = rowValues[c];
                    cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                }

                if (r % 10 == 0 || r == rows.Count - 1)
                    progress?.Report((int)((r + 1) * 100L / total));
            }

            try { sheet.Columns().AdjustToContents(); }
            catch { sheet.Columns(1, Math.Max(1, headers.Length)).Width = 22; }

            var destination = Path.GetFullPath(filePath);
            var temp = Path.Combine(Path.GetDirectoryName(destination)!, "." + Guid.NewGuid().ToString("N") + ".xlsx");
            try
            {
                workbook.SaveAs(temp);
                File.Move(temp, destination, true);
            }
            catch (IOException ex)
            {
                throw new InvalidOperationException("Không thể ghi file Excel vì file đích đang được mở ở chương trình khác. Hãy đóng file rồi thử lại.", ex);
            }
            finally
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
            progress?.Report(100);
        });
    }
}
