using Microsoft.Data.SqlClient;
using QuanLyKyTucXa.Infrastructure.Services;

namespace QuanLyKyTucXa.Tests.Integration;

public sealed class DatabaseBootstrapIntegrationTests
{
    private const string TempDbName = "QuanLyKTXDB_AutoBootstrapTest";

    private static string BuildConnectionString(string databaseName)
    {
        var server = Environment.GetEnvironmentVariable("KTX_TEST_SERVER") ?? "localhost";
        return $"Server={server};Database={databaseName};Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=True";
    }

    [Fact]
    public async Task InitializeLatestDatabaseAsync_CreatesFreshDatabaseAndReloadsIdempotently()
    {
        var masterConnStr = BuildConnectionString("master");
        var tempConnStr = BuildConnectionString(TempDbName);

        await DropTempDatabaseIfExistsAsync(masterConnStr);
        try
        {
            var missingProbe = await DatabaseBootstrapService.ProbeAsync(tempConnStr, timeoutSeconds: 5);
            Assert.Equal(DatabaseProbeStatus.ServerReadyDatabaseMissing, missingProbe.Status);

            var messages = new List<string>();
            var progress = new Progress<string>(m => messages.Add(m));

            // Lần 1: DB chưa tồn tại -> tự tạo mới & nạp LatestData.sql
            await DatabaseBootstrapService.InitializeLatestDatabaseAsync(tempConnStr, AppContext.BaseDirectory, progress);

            var readyProbe = await DatabaseBootstrapService.ProbeAsync(tempConnStr, timeoutSeconds: 5);
            Assert.Equal(DatabaseProbeStatus.DatabaseReady, readyProbe.Status);

            await VerifySnapshotMetricsAsync(tempConnStr);

            // Lần 2: DB đã tồn tại -> nạp đè lại LatestData.sql thành công, không nhân đôi dữ liệu
            await DatabaseBootstrapService.InitializeLatestDatabaseAsync(tempConnStr, AppContext.BaseDirectory);
            await VerifySnapshotMetricsAsync(tempConnStr);
        }
        finally
        {
            await DropTempDatabaseIfExistsAsync(masterConnStr);
        }
    }

    private static async Task VerifySnapshotMetricsAsync(string connectionString)
    {
        await using var conn = new SqlConnection(connectionString);
        await conn.OpenAsync();

        var tableCount = await ScalarIntAsync(conn, "SELECT COUNT(*) FROM sys.tables WHERE is_ms_shipped = 0");
        Assert.Equal(22, tableCount);

        var studentCount = await ScalarIntAsync(conn, "SELECT COUNT(*) FROM dbo.SinhVien");
        Assert.Equal(9, studentCount);

        var invoiceCount = await ScalarIntAsync(conn, "SELECT COUNT(*) FROM dbo.HoaDon");
        Assert.Equal(56, invoiceCount);

        var addedPrograms = await ScalarIntAsync(
            conn,
            "SELECT COUNT(*) FROM dbo.DanhMucNganh WHERE MaNganh IN (N'ANH', N'KDQT', N'KTM', N'QLDT')");
        Assert.Equal(4, addedPrograms);

        var classCount = await ScalarIntAsync(conn, "SELECT COUNT(*) FROM dbo.DanhMucLop");
        Assert.Equal(176, classCount);

        var positiveMonths = 0;
        await using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "EXEC dbo.sp_ThongKeDoanhThuTheoThang @Nam = 2026";
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var revenue = Convert.ToDecimal(reader["TongDoanhThu"]);
                if (revenue > 0)
                    positiveMonths++;
            }
        }
        Assert.Equal(12, positiveMonths);
    }

    private static async Task<int> ScalarIntAsync(SqlConnection conn, string sql)
    {
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        return Convert.ToInt32(await cmd.ExecuteScalarAsync());
    }

    private static async Task DropTempDatabaseIfExistsAsync(string masterConnectionString)
    {
        SqlConnection.ClearAllPools();
        await using var conn = new SqlConnection(masterConnectionString);
        await conn.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = $"""
            IF DB_ID(N'{TempDbName}') IS NOT NULL
            BEGIN
                ALTER DATABASE [{TempDbName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                DROP DATABASE [{TempDbName}];
            END
            """;
        await cmd.ExecuteNonQueryAsync();
    }
}
