using System.Security.Cryptography;
using System.Text;
using QuanLyKyTucXa.Infrastructure.Security;

namespace QuanLyKyTucXa.Tests.Unit;

[Trait("Category", "Unit")]
public sealed class PasswordHashTests
{
    [Fact]
    public void Create_ProducesPbkdf2Sha256With600kAndRandomSalt()
    {
        var h1 = PasswordHash.Create("Ktx@2026!");
        var h2 = PasswordHash.Create("Ktx@2026!");

        Assert.StartsWith("PBKDF2-SHA256$600000$", h1, StringComparison.Ordinal);
        Assert.StartsWith("PBKDF2-SHA256$600000$", h2, StringComparison.Ordinal);
        Assert.NotEqual(h1, h2);
        Assert.Equal(4, h1.Split('$').Length);
    }

    [Fact]
    public void Verify_CorrectAndWrongPassword_WorksWithoutUpgrade()
    {
        var stored = PasswordHash.Create("Admin@123");

        Assert.True(PasswordHash.Verify("Admin@123", stored, out var upgradeRight));
        Assert.False(upgradeRight);

        Assert.False(PasswordHash.Verify("Wrong@123", stored, out var upgradeWrong));
        Assert.False(upgradeWrong);
    }

    [Fact]
    public void Verify_LegacySha256HexHash_ReturnsTrueAndRequestsUpgrade()
    {
        var legacy = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("LegacyPass1!")));

        Assert.True(PasswordHash.Verify("LegacyPass1!", legacy, out var needsUpgrade));
        Assert.True(needsUpgrade);

        Assert.False(PasswordHash.Verify("WrongPass1!", legacy, out _));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Short1!")]
    [InlineData("alllower1!")]
    [InlineData("ALLUPPER1!")]
    [InlineData("NoDigits!!")]
    [InlineData("NoSpecial1")]
    [InlineData("Has Space1!")]
    public void ValidateNew_RejectsWeakPasswords(string password)
    {
        Assert.Throws<InvalidOperationException>(() => PasswordHash.ValidateNew(password));
    }

    [Fact]
    public void ValidateNew_AcceptsStrongPassword()
    {
        var ex = Record.Exception(() => PasswordHash.ValidateNew("Ktx@2026!"));
        Assert.Null(ex);
    }
}
