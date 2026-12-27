using ClosedXML.Excel;
using QuanLyKyTucXa.Infrastructure;
using QuanLyKyTucXa.Infrastructure.ImportExport;

namespace QuanLyKyTucXa.Tests.Unit;

[Trait("Category", "Unit")]
public sealed class SinhVienExcelServiceTests
{
    private static string TempXlsx() =>
        Path.Combine(Path.GetTempPath(), $"ktx_test_{Guid.NewGuid():N}.xlsx");

    [Fact]
    public void WriteTemplate_And_ReadBack_MatchesColumnsAndAllowsEmptyEmail()
    {
        var path = TempXlsx();
        try
        {
            var students = new List<SinhVien>
            {
                new()
                {
                    MaSv = "SV2099010",
                    HoTen = "Lê Văn Một",
                    NgaySinh = new DateOnly(2005, 3, 12),
                    GioiTinh = "Nam",
                    Cccd = "001205111001",
                    SoDienThoai = "0988111001",
                    Email = "mot@ktx.edu.vn",
                    Lop = "CNTT1-K17",
                    Khoa = "Công nghệ thông tin",
                    QueQuan = "Hà Nội",
                    TrangThai = "Chờ xếp phòng"
                },
                new()
                {
                    MaSv = "SV2099011",
                    HoTen = "Phạm Thị Hai",
                    NgaySinh = new DateOnly(2005, 7, 22),
                    GioiTinh = "Nữ",
                    Cccd = "001205111002",
                    SoDienThoai = "0988111002",
                    Email = null,
                    Lop = "KT1-K17",
                    Khoa = "Kinh tế",
                    QueQuan = "Nam Định",
                    TrangThai = "Chờ xếp phòng"
                }
            };

            SinhVienExcelService.Write(path, students, template: true);
            var preview = SinhVienExcelService.Read(path);

            Assert.Empty(preview.Errors);
            Assert.Equal(2, preview.Students.Count);
            Assert.Equal("mot@ktx.edu.vn", preview.Students[0].Email);
            Assert.Null(preview.Students[1].Email);
            Assert.Equal(new DateOnly(2005, 3, 12), preview.Students[0].NgaySinh);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void Read_RejectsFormulaCells()
    {
        var path = TempXlsx();
        try
        {
            SinhVienExcelService.Write(path, [], template: true);
            using (var wb = new XLWorkbook(path))
            {
                var ws = wb.Worksheet("SinhVien");
                ws.Cell(2, 1).FormulaA1 = "=\"SV\"&\"2099099\"";
                ws.Cell(2, 2).Value = "Nguyễn Công Thức";
                ws.Cell(2, 3).Value = new DateTime(2005, 1, 1);
                ws.Cell(2, 4).Value = "Nam";
                ws.Cell(2, 5).Value = "001205111099";
                ws.Cell(2, 6).Value = "0988111099";
                ws.Cell(2, 8).Value = "CNTT1-K17";
                ws.Cell(2, 9).Value = "Công nghệ thông tin";
                wb.Save();
            }

            var preview = SinhVienExcelService.Read(path);
            Assert.Empty(preview.Students);
            Assert.Contains(preview.Errors, e => e.Contains("công thức", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void Read_HandlesExcelDateTimeAndFormattedDateStrings()
    {
        var path = TempXlsx();
        try
        {
            SinhVienExcelService.Write(path, [], template: false);
            using (var wb = new XLWorkbook(path))
            {
                var ws = wb.Worksheet("SinhVien");
                void AddRow(int row, string id, string cccd, string phone, XLCellValue dob)
                {
                    ws.Cell(row, 1).Value = id;
                    ws.Cell(row, 2).Value = "Trần Văn Ngày";
                    ws.Cell(row, 3).Value = dob;
                    ws.Cell(row, 4).Value = "Nam";
                    ws.Cell(row, 5).Value = cccd;
                    ws.Cell(row, 6).Value = phone;
                    ws.Cell(row, 8).Value = "CNTT1-K17";
                    ws.Cell(row, 9).Value = "Công nghệ thông tin";
                }

                AddRow(2, "SV2099021", "001205222001", "0988222001", new DateTime(2004, 11, 5));
                AddRow(3, "SV2099022", "001205222002", "0988222002", "15/08/2005");
                AddRow(4, "SV2099023", "001205222003", "0988222003", "2006-02-20");
                wb.Save();
            }

            var preview = SinhVienExcelService.Read(path);
            Assert.Empty(preview.Errors);
            Assert.Equal(3, preview.Students.Count);
            Assert.Equal(new DateOnly(2004, 11, 5), preview.Students[0].NgaySinh);
            Assert.Equal(new DateOnly(2005, 8, 15), preview.Students[1].NgaySinh);
            Assert.Equal(new DateOnly(2006, 2, 20), preview.Students[2].NgaySinh);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void Read_EmptyDataSheet_ReturnsError()
    {
        var path = TempXlsx();
        try
        {
            SinhVienExcelService.Write(path, [], template: true);
            var preview = SinhVienExcelService.Read(path);
            Assert.Empty(preview.Students);
            Assert.Contains(preview.Errors, e => e.Contains("chưa có dữ liệu", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void Read_WhenFileIsAlreadyOpenedByAnotherProcessWithReadWrite_StillSucceeds()
    {
        var path = TempXlsx();
        try
        {
            var students = new List<SinhVien>
            {
                new()
                {
                    MaSv = "SV2099030",
                    HoTen = "Lê Đang Mở",
                    NgaySinh = new DateOnly(2005, 5, 10),
                    GioiTinh = "Nam",
                    Cccd = "001205333001",
                    SoDienThoai = "0988333001",
                    Email = null,
                    Lop = "CNTT1-K17",
                    Khoa = "Công nghệ thông tin",
                    QueQuan = "Hà Nội",
                    TrangThai = "Chờ xếp phòng"
                }
            };
            SinhVienExcelService.Write(path, students, template: true);

            using var externalLock = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);
            var preview = SinhVienExcelService.Read(path);

            Assert.Empty(preview.Errors);
            Assert.Single(preview.Students);
            Assert.Equal("SV2099030", preview.Students[0].MaSv);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void Read_WhenFileIsCorruptedOrNotValidXlsx_ThrowsFriendlyVietnameseMessage()
    {
        var path = TempXlsx();
        try
        {
            File.WriteAllText(path, "Day khong phai file Excel hop le.");
            var ex = Assert.Throws<InvalidOperationException>(() => SinhVienExcelService.Read(path));
            Assert.Contains("định dạng Excel", ex.Message, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
