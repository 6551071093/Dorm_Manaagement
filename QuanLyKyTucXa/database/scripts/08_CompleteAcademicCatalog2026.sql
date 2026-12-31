USE QuanLyKTXDB;
GO
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET QUOTED_IDENTIFIER ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET NUMERIC_ROUNDABORT OFF;
GO

/* Add the missing 2026 academic programs and simulated class groups. */
IF OBJECT_ID(N'dbo.DanhMucKhoa', N'U') IS NULL
   OR OBJECT_ID(N'dbo.DanhMucNganh', N'U') IS NULL
   OR OBJECT_ID(N'dbo.DanhMucLop', N'U') IS NULL
    THROW 51000, N'Thiếu bảng danh mục khoa/ngành/lớp; hãy chạy script tạo cấu trúc trước.', 1;

BEGIN TRY
    BEGIN TRANSACTION;

    INSERT dbo.DanhMucKhoa (MaKhoa, TenKhoa, Nguon)
    SELECT v.MaKhoa, v.TenKhoa, N'https://utc2.edu.vn/gioi-thieu/cac-khoa-bo-mon'
    FROM (VALUES
        (N'CT', N'Công trình'),
        (N'KHCB', N'Khoa học cơ bản'),
        (N'KTCN', N'Kỹ thuật Công nghệ'),
        (N'KTVT', N'Kinh tế - Vận tải')
    ) AS v(MaKhoa, TenKhoa)
    WHERE NOT EXISTS (SELECT 1 FROM dbo.DanhMucKhoa k WHERE k.MaKhoa = v.MaKhoa);

    DECLARE @MissingPrograms TABLE (MaNganh NVARCHAR(20), TenNganh NVARCHAR(150), MaKhoa NVARCHAR(20));
    INSERT @MissingPrograms (MaNganh, TenNganh, MaKhoa) VALUES
        (N'ANH', N'Ngôn ngữ Anh', N'KHCB'),
        (N'KDQT', N'Kinh doanh quốc tế', N'KTVT'),
        (N'KTM', N'Kỹ thuật máy tính (vi mạch bán dẫn)', N'KTCN'),
        (N'QLDT', N'Quản lý đô thị và công trình', N'CT');

    INSERT dbo.DanhMucNganh (MaNganh, TenNganh, MaKhoa)
    SELECT p.MaNganh, p.TenNganh, p.MaKhoa
    FROM @MissingPrograms p
    WHERE NOT EXISTS (SELECT 1 FROM dbo.DanhMucNganh n WHERE n.MaNganh = p.MaNganh);

    -- Keep names and faculty assignments correct when an earlier run used a
    -- mismatched client code page.
    UPDATE n
    SET n.TenNganh = p.TenNganh,
        n.MaKhoa = p.MaKhoa
    FROM dbo.DanhMucNganh n
    JOIN @MissingPrograms p ON p.MaNganh = n.MaNganh;

    INSERT dbo.DanhMucLop (MaLop, MaNganh, KhoaHoc, LaLopMoPhong)
    SELECT CONCAT(p.MaNganh, s.SoLop, N'-K', k.KhoaHoc), p.MaNganh, k.KhoaHoc, 1
    FROM @MissingPrograms p
    CROSS JOIN (VALUES (64), (65), (66), (67)) AS k(KhoaHoc)
    CROSS JOIN (VALUES (1), (2)) AS s(SoLop)
    WHERE NOT EXISTS (
        SELECT 1 FROM dbo.DanhMucLop l
        WHERE l.MaLop = CONCAT(p.MaNganh, s.SoLop, N'-K', k.KhoaHoc)
    );

    UPDATE s
    SET Lop = v.LopMoi, Khoa = v.KhoaMoi
    FROM dbo.SinhVien s
    JOIN (VALUES
        (N'SV2026001', N'CNTT1-K17', N'Công nghệ thông tin', N'CNTT1-K66', N'Kỹ thuật Công nghệ'),
        (N'SV2026002', N'KT1-K17', N'Kinh tế', N'KTOAN1-K66', N'Kinh tế - Vận tải'),
        (N'SV2026003', N'KTPM2-K17', N'Công nghệ thông tin', N'CNTT2-K66', N'Kỹ thuật Công nghệ'),
        (N'SV2026004', N'HTTT1-K17', N'Công nghệ thông tin', N'CNTT1-K67', N'Kỹ thuật Công nghệ'),
        (N'SV2026005', N'MKT2-K17', N'Quản trị kinh doanh', N'QTKD2-K66', N'Kinh tế - Vận tải'),
        (N'SV2026006', N'KHMT1-K18', N'Công nghệ thông tin', N'CNTT2-K67', N'Kỹ thuật Công nghệ')
    ) AS v(MaSV, LopCu, KhoaCu, LopMoi, KhoaMoi)
      ON s.MaSV = v.MaSV AND s.Lop = v.LopCu AND s.Khoa = v.KhoaCu;

    COMMIT TRANSACTION;
    SELECT k.TenKhoa, COUNT(DISTINCT n.MaNganh) AS SoNganh, COUNT(l.MaLop) AS SoLop
    FROM dbo.DanhMucKhoa k
    LEFT JOIN dbo.DanhMucNganh n ON n.MaKhoa = k.MaKhoa
    LEFT JOIN dbo.DanhMucLop l ON l.MaNganh = n.MaNganh
    GROUP BY k.TenKhoa
    ORDER BY k.TenKhoa;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
