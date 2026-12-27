using System.Data;
using Microsoft.Data.SqlClient;

namespace QuanLyKyTucXa.Infrastructure.AdoNet;

public sealed record DashboardSummaryRow(
    int TongSinhVien,
    int TongPhong,
    int TongGiuong,
    int GiuongDangO,
    decimal TyLeLapDay,
    decimal DoanhThuThangHienTai,
    int SuCoChuaXuLy);

public sealed record MonthlyRevenueRow(
    int Thang,
    decimal TongDoanhThu,
    int SoGiaoDich);

public sealed record TowerOccupancyRow(
    string MaToa,
    string TenToa,
    int TongPhong,
    int TongCho,
    int DaO,
    int ChoTrong,
    decimal TyLeLapDay);

public sealed record OverdueInvoiceRow(
    string MaHoaDon,
    string MaHopDong,
    string MaSv,
    string TenSinhVien,
    string? SoDienThoai,
    string MaPhong,
    string TenPhong,
    string MaToa,
    string TenToa,
    int Thang,
    int Nam,
    decimal TongTien,
    decimal DaThanhToan,
    decimal ConNo,
    DateOnly HanThanhToan,
    string TrangThai);

public sealed record IncidentCostByMonthRow(
    int Thang,
    int SoSuCo,
    decimal TongChiPhi);

/// <summary>
/// Repository ADO.NET thuần gọi trực tiếp Stored Procedure và View báo cáo trong SQL Server.
/// </summary>
public sealed class AdoBaoCaoRepository
{
    private readonly AdoNetDatabaseHelper _db;

    public AdoBaoCaoRepository(string connectionString)
    {
        _db = new AdoNetDatabaseHelper(connectionString);
    }

    public async Task<DashboardSummaryRow> GetDashboardSummaryAsync()
    {
        var row = await _db.QuerySingleOrDefaultAsync(
            "dbo.sp_ThongKeDashboard",
            CommandType.StoredProcedure,
            reader => new DashboardSummaryRow(
                ReadInt(reader, "TongSinhVien"),
                ReadInt(reader, "TongPhong"),
                ReadInt(reader, "TongGiuong"),
                ReadInt(reader, "GiuongDangO"),
                ReadDecimal(reader, "TyLeLapDay"),
                ReadDecimal(reader, "DoanhThuThangHienTai"),
                ReadInt(reader, "SuCoChuaXuLy")));

        return row ?? new DashboardSummaryRow(0, 0, 0, 0, 0m, 0m, 0);
    }

    public Task<List<MonthlyRevenueRow>> GetMonthlyRevenueAsync(int year)
    {
        return _db.QueryListAsync(
            "dbo.sp_ThongKeDoanhThuTheoThang",
            CommandType.StoredProcedure,
            reader => new MonthlyRevenueRow(
                ReadInt(reader, "Thang"),
                ReadDecimal(reader, "TongDoanhThu"),
                ReadInt(reader, "SoGiaoDich")),
            new SqlParameter("@Nam", SqlDbType.Int) { Value = year });
    }

    public async Task<List<OverdueInvoiceRow>> GetOverdueInvoicesAsync(int? month = null, int? year = null)
    {
        var rows = await _db.QueryListAsync(
            "dbo.sp_GetSinhVienChuaThanhToanHoaDon",
            CommandType.StoredProcedure,
            reader => new OverdueInvoiceRow(
                ReadString(reader, "MaHoaDon"),
                ReadString(reader, "MaHopDong"),
                ReadString(reader, "MaSV"),
                ReadString(reader, "TenSinhVien"),
                ReadNullableString(reader, "SoDienThoai"),
                ReadString(reader, "MaPhong"),
                ReadString(reader, "TenPhong"),
                HasColumn(reader, "MaToa") ? ReadString(reader, "MaToa") : string.Empty,
                ReadString(reader, "TenToa"),
                ReadInt(reader, "Thang"),
                ReadInt(reader, "Nam"),
                ReadDecimal(reader, "TongTien"),
                ReadDecimal(reader, "DaThanhToan"),
                ReadDecimal(reader, "ConNo"),
                DateOnly.FromDateTime(reader.GetDateTime(reader.GetOrdinal("HanThanhToan"))),
                ReadString(reader, "TrangThai")),
            new SqlParameter("@Thang", SqlDbType.Int) { Value = month.HasValue ? month.Value : DBNull.Value },
            new SqlParameter("@Nam", SqlDbType.Int) { Value = year.HasValue ? year.Value : DBNull.Value });

        if (!rows.Any(x => string.IsNullOrWhiteSpace(x.MaToa)))
            return rows;

        // Tương thích ngược khi máy thành viên chưa chạy lại 03_StoredProcedures_Views.sql (SP cũ thiếu cột MaToa).
        var roomToTower = (await _db.QueryListAsync(
                "SELECT MaPhong, MaToa FROM dbo.Phong",
                CommandType.Text,
                reader => (MaPhong: ReadString(reader, "MaPhong"), MaToa: ReadString(reader, "MaToa"))))
            .GroupBy(x => x.MaPhong, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().MaToa, StringComparer.OrdinalIgnoreCase);

        for (var i = 0; i < rows.Count; i++)
        {
            var item = rows[i];
            if (!string.IsNullOrWhiteSpace(item.MaToa)) continue;

            string resolvedTower;
            if (roomToTower.TryGetValue(item.MaPhong, out var mappedTower) && !string.IsNullOrWhiteSpace(mappedTower))
            {
                resolvedTower = mappedTower;
            }
            else
            {
                var dashIndex = item.MaPhong.IndexOf('-');
                resolvedTower = dashIndex > 0 ? item.MaPhong[..dashIndex] : item.MaPhong;
            }

            rows[i] = item with { MaToa = resolvedTower };
        }

        return rows;
    }

    public Task<List<TowerOccupancyRow>> GetTowerOccupancyAsync()
    {
        const string sql = """
            SELECT
                MaToa,
                TenToa,
                COUNT(1) AS TongPhong,
                ISNULL(SUM(SoChoToiDa), 0) AS TongCho,
                ISNULL(SUM(SoNguoiHienTai), 0) AS DaO,
                ISNULL(SUM(SoChoTrong), 0) AS ChoTrong,
                CASE
                    WHEN ISNULL(SUM(SoChoToiDa), 0) > 0
                        THEN CAST((CAST(SUM(SoNguoiHienTai) AS FLOAT) / SUM(SoChoToiDa)) * 100 AS DECIMAL(5,2))
                    ELSE 0
                END AS TyLeLapDay
            FROM dbo.vw_TinhTrangPhongKTX
            GROUP BY MaToa, TenToa
            ORDER BY MaToa;
            """;

        return _db.QueryListAsync(
            sql,
            CommandType.Text,
            reader => new TowerOccupancyRow(
                ReadString(reader, "MaToa"),
                ReadString(reader, "TenToa"),
                ReadInt(reader, "TongPhong"),
                ReadInt(reader, "TongCho"),
                ReadInt(reader, "DaO"),
                ReadInt(reader, "ChoTrong"),
                ReadDecimal(reader, "TyLeLapDay")));
    }

    public Task<List<IncidentCostByMonthRow>> GetIncidentCostByMonthAsync(int year)
    {
        const string sql = """
            WITH Months AS (
                SELECT 1 AS Thang UNION ALL SELECT 2 UNION ALL SELECT 3 UNION ALL SELECT 4
                UNION ALL SELECT 5 UNION ALL SELECT 6 UNION ALL SELECT 7 UNION ALL SELECT 8
                UNION ALL SELECT 9 UNION ALL SELECT 10 UNION ALL SELECT 11 UNION ALL SELECT 12
            )
            SELECT
                m.Thang,
                COUNT(s.MaSuCo) AS SoSuCo,
                ISNULL(SUM(s.ChiPhiSuaChua), 0) AS TongChiPhi
            FROM Months m
            LEFT JOIN dbo.SuCo s
                ON MONTH(s.NgayBao) = m.Thang
                AND YEAR(s.NgayBao) = @Nam
                AND s.TrangThai <> N'Hủy'
            GROUP BY m.Thang
            ORDER BY m.Thang;
            """;

        return _db.QueryListAsync(
            sql,
            CommandType.Text,
            reader => new IncidentCostByMonthRow(
                ReadInt(reader, "Thang"),
                ReadInt(reader, "SoSuCo"),
                ReadDecimal(reader, "TongChiPhi")),
            new SqlParameter("@Nam", SqlDbType.Int) { Value = year });
    }

    private static bool HasColumn(SqlDataReader reader, string column)
    {
        for (var i = 0; i < reader.FieldCount; i++)
        {
            if (string.Equals(reader.GetName(i), column, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private static int ReadInt(SqlDataReader reader, string column)
    {
        var ordinal = reader.GetOrdinal(column);
        return reader.IsDBNull(ordinal) ? 0 : Convert.ToInt32(reader.GetValue(ordinal));
    }

    private static decimal ReadDecimal(SqlDataReader reader, string column)
    {
        var ordinal = reader.GetOrdinal(column);
        return reader.IsDBNull(ordinal) ? 0m : Convert.ToDecimal(reader.GetValue(ordinal));
    }

    private static string ReadString(SqlDataReader reader, string column)
    {
        var ordinal = reader.GetOrdinal(column);
        return reader.IsDBNull(ordinal) ? string.Empty : Convert.ToString(reader.GetValue(ordinal)) ?? string.Empty;
    }

    private static string? ReadNullableString(SqlDataReader reader, string column)
    {
        var ordinal = reader.GetOrdinal(column);
        return reader.IsDBNull(ordinal) ? null : Convert.ToString(reader.GetValue(ordinal));
    }
}
