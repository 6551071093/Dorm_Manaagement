using QuanLyKyTucXa.Infrastructure.Services;

namespace QuanLyKyTucXa.Tests.Unit;

public sealed class DatabaseBootstrapServiceTests
{
    [Fact]
    public void SplitSqlBatches_SplitsStandaloneGoAndIgnoresEmbeddedWord()
    {
        const string sql = """
            -- Header
            SELECT 'CHICAGO' AS City, 'CATEGORY' AS Kind;
            GO
            
            SELECT 1;
            go;
            
            SELECT 2;
            GO -- trailing comment
            SELECT 3;
            """;

        var batches = DatabaseBootstrapService.SplitSqlBatches(sql);

        Assert.Equal(4, batches.Count);
        Assert.Contains("'CHICAGO'", batches[0]);
        Assert.Contains("'CATEGORY'", batches[0]);
        Assert.Equal("SELECT 1;", batches[1]);
        Assert.Equal("SELECT 2;", batches[2]);
        Assert.Equal("SELECT 3;", batches[3]);
    }

    [Fact]
    public void TryFindDatabaseDirectory_FindsRepoDatabaseAndFailsForEmptyFolder()
    {
        var found = DatabaseBootstrapService.TryFindDatabaseDirectory(
            AppContext.BaseDirectory,
            out var dbDir,
            out var error);

        Assert.True(found, error);
        Assert.True(File.Exists(Path.Combine(dbDir, "scripts", "01_CreateDatabase_Tables.sql")));
        Assert.True(File.Exists(Path.Combine(dbDir, "snapshots", "LatestData.sql")));

        var tempDir = Path.Combine(Path.GetTempPath(), "ktx_empty_dir_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var foundEmpty = DatabaseBootstrapService.TryFindDatabaseDirectory(tempDir, out _, out var emptyError);
            Assert.False(foundEmpty);
            Assert.Contains("database\\", emptyError);
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Theory]
    [InlineData("master")]
    [InlineData("tempdb")]
    [InlineData("QuanLyKTXDB; DROP TABLE X;--")]
    public async Task InitializeLatestDatabaseAsync_RejectsUnsafeDatabaseNames(string invalidDbName)
    {
        var connStr = $"Server=localhost;Database={invalidDbName};Trusted_Connection=True;TrustServerCertificate=True;";

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            DatabaseBootstrapService.InitializeLatestDatabaseAsync(connStr, AppContext.BaseDirectory));
    }
}
