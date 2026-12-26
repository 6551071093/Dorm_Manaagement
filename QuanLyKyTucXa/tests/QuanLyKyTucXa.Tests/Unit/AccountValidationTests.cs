using QuanLyKyTucXa.Infrastructure;
using QuanLyKyTucXa.Infrastructure.Security;
using QuanLyKyTucXa.Infrastructure.Services;

namespace QuanLyKyTucXa.Tests.Unit;

[Trait("Category", "Unit")]
public sealed class AccountValidationTests
{
    [Theory]
    [InlineData("admin")]
    [InlineData("sv_2026.01")]
    [InlineData("user-1@ktx")]
    public void Username_AcceptsValidValues(string input)
    {
        Assert.Equal(input, AccountValidation.Username($"  {input}  "));
    }

    [Theory]
    [InlineData("")]
    [InlineData("ab")]
    [InlineData(".abc")]
    [InlineData("abc.")]
    [InlineData("a..b")]
    [InlineData("nguoi dung")]
    [InlineData("tênđăngnhập")]
    public void Username_RejectsInvalidValues(string input)
    {
        Assert.Throws<InvalidOperationException>(() => AccountValidation.Username(input));
    }

    [Fact]
    public void FullName_NormalizesWhitespace_AndRejectsDigitsOrSymbols()
    {
        Assert.Equal("Nguyễn Văn An", AccountValidation.FullName("  Nguyễn   Văn\tAn  "));
        Assert.Throws<InvalidOperationException>(() => AccountValidation.FullName("Nguyen Van 1"));
        Assert.Throws<InvalidOperationException>(() => AccountValidation.FullName("A"));
        Assert.Throws<InvalidOperationException>(() => AccountValidation.FullName("An@Ktx"));
    }

    [Fact]
    public void Email_NormalizesToLowercase_AndRejectsInvalidDomains()
    {
        Assert.Equal("student@ktx.edu.vn", AccountValidation.Email("  Student@KTX.edu.vn  "));
        Assert.Throws<InvalidOperationException>(() => AccountValidation.Email("bad..mail@gmail.com"));
        Assert.Throws<InvalidOperationException>(() => AccountValidation.Email("user.@gmail.com"));
        Assert.Throws<InvalidOperationException>(() => AccountValidation.Email("user@example.invalid"));
        Assert.Throws<InvalidOperationException>(() => AccountValidation.Email("no domain@gmail"));
    }

    [Fact]
    public void SinhVienValidateAndNormalize_AllowsEmptyEmail_AndValidatesWhenProvided()
    {
        var studentEmptyEmail = new SinhVien
        {
            MaSv = "SV2099001",
            HoTen = "Nguyễn Văn Test",
            NgaySinh = new DateOnly(2005, 5, 10),
            GioiTinh = "Nam",
            Cccd = "001205999001",
            SoDienThoai = "0912345678",
            Email = "   ",
            Lop = "CNTT1-K17",
            Khoa = "Công nghệ thông tin"
        };
        SinhVienService.ValidateAndNormalize(studentEmptyEmail);
        Assert.Null(studentEmptyEmail.Email);

        var studentWithEmail = new SinhVien
        {
            MaSv = "SV2099002",
            HoTen = "Trần Thị Test",
            NgaySinh = new DateOnly(2005, 6, 15),
            GioiTinh = "Nữ",
            Cccd = "001205999002",
            SoDienThoai = "0912345679",
            Email = "Test.SV@KTX.EDU.VN",
            Lop = "KT1-K17",
            Khoa = "Kinh tế"
        };
        SinhVienService.ValidateAndNormalize(studentWithEmail);
        Assert.Equal("test.sv@ktx.edu.vn", studentWithEmail.Email);

        studentWithEmail.Email = "invalid-email";
        Assert.Throws<InvalidOperationException>(() => SinhVienService.ValidateAndNormalize(studentWithEmail));

        studentWithEmail.Email = null;
        studentWithEmail.Cccd = "12345";
        Assert.Throws<InvalidOperationException>(() => SinhVienService.ValidateAndNormalize(studentWithEmail));

        studentWithEmail.Cccd = "001205999002";
        studentWithEmail.SoDienThoai = "1234567890";
        Assert.Throws<InvalidOperationException>(() => SinhVienService.ValidateAndNormalize(studentWithEmail));
    }
}
