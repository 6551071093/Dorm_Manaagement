using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using QuanLyKyTucXa.Infrastructure.Data.Context;
using QuanLyKyTucXa.Infrastructure.Security;
using QuanLyKyTucXa.Infrastructure.Services;

namespace QuanLyKyTucXa.Tests.Integration;

[CollectionDefinition("SqlIntegration")]
public sealed class SqlIntegrationCollection : ICollectionFixture<SqlTestDatabaseFixture>;

public sealed class SqlTestDatabaseFixture : IAsyncLifetime
{
    public const string TestDatabaseName = "QuanLyKTXDB_Test";
    private readonly string _server = Environment.GetEnvironmentVariable("KTX_TEST_SERVER") ?? "localhost";

    public string MasterConnectionString =>
        $"Server={_server};Database=master;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=True";

    public string ConnectionString =>
        $"Server={_server};Database={TestDatabaseName};Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=True";

    public string RepoRoot { get; } = FindRepoRoot();

    public AppDbContext CreateDb() => AppDbContextFactory.Create(ConnectionString);

    public async Task InitializeAsync()
    {
        await ExecuteSqlBatchesAsync(MasterConnectionString, $"""
            IF DB_ID(N'{TestDatabaseName}') IS NOT NULL
            BEGIN
                ALTER DATABASE [{TestDatabaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                DROP DATABASE [{TestDatabaseName}];
            END
            CREATE DATABASE [{TestDatabaseName}];
            """);

        string[] scripts =
        [
            "01_CreateDatabase_Tables.sql",
            "02_CreateIndexes_Triggers.sql",
            "03_StoredProcedures_Views.sql",
            "05_UpdateSchema_Catalog.sql",
            "07_UpdateSchema_RoomAssetsHandover.sql",
            "04_InsertSampleData.sql"
        ];

        foreach (var script in scripts)
            await ExecuteScriptFileAsync(script);
    }

    public async Task ResetSampleDataAsync()
    {
        await ExecuteScriptFileAsync("04_InsertSampleData.sql");
    }

    public async Task ExecuteScriptFileAsync(string fileName)
    {
        var path = Path.Combine(RepoRoot, "database", "scripts", fileName);
        var sql = await File.ReadAllTextAsync(path);
        sql = sql.Replace("QuanLyKTXDB", TestDatabaseName, StringComparison.OrdinalIgnoreCase);
        await ExecuteSqlBatchesAsync(ConnectionString, sql);
    }

    public async Task ExecuteSqlBatchesAsync(string connectionString, string sql)
    {
        var batches = Regex.Split(sql, @"^\s*GO\s*;?\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase);
        await using var conn = new SqlConnection(connectionString);
        await conn.OpenAsync();
        foreach (var raw in batches)
        {
            var batch = raw.Trim();
            if (batch.Length == 0) continue;
            await using var cmd = conn.CreateCommand();
            cmd.CommandTimeout = 120;
            cmd.CommandText = batch;
            await cmd.ExecuteNonQueryAsync();
        }
    }

    public async Task<AuthSession> LoginAsync(string username, string password)
    {
        var auth = new AuthService(CreateDb);
        return await auth.LoginAsync(username, password);
    }

    public Task DisposeAsync()
    {
        SqlConnection.ClearAllPools();
        return Task.CompletedTask;
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "database", "scripts")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Không tìm thấy thư mục database/scripts.");
    }
}
