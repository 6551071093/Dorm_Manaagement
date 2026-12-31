using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;

namespace QuanLyKyTucXa.Infrastructure.Services;

public enum DatabaseProbeStatus
{
    DatabaseReady,
    ServerReadyDatabaseMissing,
    ServerReadyDatabaseInaccessible,
    ServerConnectionFailed
}

public sealed record DatabaseProbeResult(
    DatabaseProbeStatus Status,
    string DatabaseName,
    string? ErrorMessage,
    string? ServerVersion);

/// <summary>
/// Kiểm tra trạng thái SQL Server và tự động khởi tạo / nạp dữ liệu bàn giao LatestData.sql
/// bằng Microsoft.Data.SqlClient thuần (không phụ thuộc sqlcmd, PowerShell hay SSMS).
/// </summary>
public static class DatabaseBootstrapService
{
    private const string DefaultDatabaseName = "QuanLyKTXDB";

    private static readonly Regex SafeDatabaseNameRegex =
        new(@"^[A-Za-z_][A-Za-z0-9_]{0,127}$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex GoBatchSeparatorRegex =
        new(@"^\s*GO\s*;?\s*(?:--.*)?$", RegexOptions.Multiline | RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly HashSet<string> SystemDatabases =
        new(["master", "model", "msdb", "tempdb"], StringComparer.OrdinalIgnoreCase);

    public static bool TryFindDatabaseDirectory(
        string? startDirectory,
        out string databaseDirectory,
        out string error)
    {
        databaseDirectory = string.Empty;
        error = string.Empty;

        var root = string.IsNullOrWhiteSpace(startDirectory) ? AppContext.BaseDirectory : startDirectory;
        DirectoryInfo? current;
        try
        {
            current = new DirectoryInfo(Path.GetFullPath(root));
        }
        catch (Exception ex)
        {
            error = $"Đường dẫn thư mục ứng dụng không hợp lệ: {ex.Message}";
            return false;
        }

        for (var depth = 0; depth <= 8 && current is not null; depth++, current = current.Parent)
        {
            var candidate = Path.Combine(current.FullName, "database");
            if (HasRequiredScripts(candidate))
            {
                databaseDirectory = candidate;
                return true;
            }
        }

        error =
            "Không tìm thấy bộ file SQL trong thư mục database\\ (cần scripts\\01_CreateDatabase_Tables.sql, " +
            "02_CreateIndexes_Triggers.sql, 03_StoredProcedures_Views.sql và snapshots\\LatestData.sql). " +
            "Hãy giữ thư mục database\\ nằm cạnh thư mục app\\.";
        return false;
    }

    public static async Task<DatabaseProbeResult> ProbeAsync(
        string connectionString,
        int timeoutSeconds = 5,
        CancellationToken cancellationToken = default)
    {
        SqlConnectionStringBuilder builder;
        try
        {
            builder = new SqlConnectionStringBuilder(connectionString)
            {
                ConnectTimeout = timeoutSeconds
            };
        }
        catch (Exception ex)
        {
            return new DatabaseProbeResult(
                DatabaseProbeStatus.ServerConnectionFailed,
                DefaultDatabaseName,
                $"Chuỗi kết nối không hợp lệ: {ex.Message}",
                null);
        }

        var dbName = string.IsNullOrWhiteSpace(builder.InitialCatalog)
            ? DefaultDatabaseName
            : builder.InitialCatalog.Trim();
        builder.InitialCatalog = dbName;

        try
        {
            await using var conn = new SqlConnection(builder.ConnectionString);
            await conn.OpenAsync(cancellationToken);
            return new DatabaseProbeResult(
                DatabaseProbeStatus.DatabaseReady,
                dbName,
                null,
                conn.ServerVersion);
        }
        catch (SqlException primaryEx)
        {
            try
            {
                var masterBuilder = new SqlConnectionStringBuilder(builder.ConnectionString)
                {
                    InitialCatalog = "master",
                    ConnectTimeout = timeoutSeconds,
                    Pooling = false
                };

                await using var masterConn = new SqlConnection(masterBuilder.ConnectionString);
                await masterConn.OpenAsync(cancellationToken);

                await using var cmd = masterConn.CreateCommand();
                cmd.CommandText = "SELECT CASE WHEN DB_ID(@dbName) IS NULL THEN 0 ELSE 1 END";
                cmd.Parameters.AddWithValue("@dbName", dbName);
                var exists = Convert.ToInt32(await cmd.ExecuteScalarAsync(cancellationToken)) == 1;

                return exists
                    ? new DatabaseProbeResult(
                        DatabaseProbeStatus.ServerReadyDatabaseInaccessible,
                        dbName,
                        FormatSqlError(primaryEx, dbName),
                        masterConn.ServerVersion)
                    : new DatabaseProbeResult(
                        DatabaseProbeStatus.ServerReadyDatabaseMissing,
                        dbName,
                        FormatSqlError(primaryEx, dbName),
                        masterConn.ServerVersion);
            }
            catch
            {
                return new DatabaseProbeResult(
                    DatabaseProbeStatus.ServerConnectionFailed,
                    dbName,
                    FormatSqlError(primaryEx, dbName),
                    null);
            }
        }
        catch (Exception ex)
        {
            return new DatabaseProbeResult(
                DatabaseProbeStatus.ServerConnectionFailed,
                dbName,
                ex.Message,
                null);
        }
    }

    public static IReadOnlyList<string> SplitSqlBatches(string sqlContent)
    {
        if (string.IsNullOrEmpty(sqlContent))
            return [];

        var normalized = sqlContent.TrimStart('\uFEFF');
        var rawBatches = GoBatchSeparatorRegex.Split(normalized);
        var batches = new List<string>(rawBatches.Length);

        foreach (var raw in rawBatches)
        {
            var trimmed = raw.Trim();
            if (trimmed.Length > 0)
                batches.Add(trimmed);
        }

        return batches;
    }

    public static async Task InitializeLatestDatabaseAsync(
        string targetConnectionString,
        string? baseDirectory = null,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        SqlConnectionStringBuilder targetBuilder;
        try
        {
            targetBuilder = new SqlConnectionStringBuilder(targetConnectionString);
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"Chuỗi kết nối SQL không hợp lệ: {ex.Message}", ex);
        }

        var dbName = string.IsNullOrWhiteSpace(targetBuilder.InitialCatalog)
            ? DefaultDatabaseName
            : targetBuilder.InitialCatalog.Trim();

        ValidateDatabaseName(dbName);
        targetBuilder.InitialCatalog = dbName;

        if (!TryFindDatabaseDirectory(baseDirectory, out var databaseDir, out var findError))
            throw new InvalidOperationException(findError);

        var scripts = BuildScriptPlan(databaseDir);
        var masterBuilder = new SqlConnectionStringBuilder(targetBuilder.ConnectionString)
        {
            InitialCatalog = "master",
            ConnectTimeout = 15,
            Pooling = false
        };

        SqlConnection.ClearAllPools();

        try
        {
            await using var conn = new SqlConnection(masterBuilder.ConnectionString);
            await conn.OpenAsync(cancellationToken);

            await using (var sessionCmd = conn.CreateCommand())
            {
                sessionCmd.CommandTimeout = 30;
                sessionCmd.CommandText = "SET QUOTED_IDENTIFIER ON; SET ANSI_NULLS ON;";
                await sessionCmd.ExecuteNonQueryAsync(cancellationToken);
            }

            for (var i = 0; i < scripts.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var (label, path) = scripts[i];
                progress?.Report($"Đang chạy ({i + 1}/{scripts.Count}): {label}...");

                var sql = await File.ReadAllTextAsync(path, Encoding.UTF8, cancellationToken);
                sql = RetargetDatabaseName(sql, dbName);

                var batches = SplitSqlBatches(sql);
                foreach (var batch in batches)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    await using var cmd = conn.CreateCommand();
                    cmd.CommandTimeout = 180;
                    cmd.CommandText = batch;
                    await cmd.ExecuteNonQueryAsync(cancellationToken);
                }
            }
        }
        catch (SqlException ex)
        {
            throw new InvalidOperationException(FormatBootstrapSqlError(ex, dbName), ex);
        }

        SqlConnection.ClearAllPools();
        progress?.Report($"Đang kiểm tra kết nối tới database {dbName}...");

        try
        {
            var verifyBuilder = new SqlConnectionStringBuilder(targetBuilder.ConnectionString)
            {
                ConnectTimeout = 10
            };
            await using var verifyConn = new SqlConnection(verifyBuilder.ConnectionString);
            await verifyConn.OpenAsync(cancellationToken);
        }
        catch (SqlException ex)
        {
            throw new InvalidOperationException(
                $"Đã chạy xong script nhưng chưa mở lại được database {dbName}: {FormatSqlError(ex, dbName)}", ex);
        }
    }

    public static string FormatSqlError(SqlException ex, string databaseName = DefaultDatabaseName) => ex.Number switch
    {
        4060 => $"Kết nối được SQL Server nhưng không tìm thấy database {databaseName} (hoặc tài khoản chưa có quyền truy cập).",
        18456 => "Sai tài khoản hoặc mật khẩu SQL Server (Error 18456).",
        262 or 229 or 297 or 15247 =>
            $"Tài khoản SQL hiện tại không đủ quyền tạo hoặc thao tác trên database {databaseName} (Error {ex.Number}).",
        2 or 53 or -1 =>
            "Không tìm thấy máy chủ SQL Server. Kiểm tra tên Server/IP, dịch vụ SQL Server (MSSQLSERVER) đã chạy chưa, hoặc Firewall cổng 1433.",
        _ => $"Lỗi SQL Server ({ex.Number}): {ex.Message}"
    };

    private static string FormatBootstrapSqlError(SqlException ex, string databaseName) => ex.Number switch
    {
        262 or 229 or 297 or 15247 =>
            $"Tài khoản SQL hiện tại không đủ quyền tạo database hoặc bảng (Error {ex.Number}). " +
            "Hãy dùng Windows Authentication của tài khoản quản trị máy, hoặc đăng nhập bằng tài khoản SQL quản trị như sa.",
        18456 => "Sai tài khoản hoặc mật khẩu SQL Server (Error 18456).",
        2 or 53 or -1 =>
            "Mất kết nối tới máy chủ SQL Server khi đang khởi tạo dữ liệu. Kiểm tra dịch vụ SQL Server và thử lại.",
        _ => $"Không thể khởi tạo database {databaseName} (Error {ex.Number}): {ex.Message}"
    };

    private static void ValidateDatabaseName(string dbName)
    {
        if (SystemDatabases.Contains(dbName))
            throw new InvalidOperationException(
                $"Không được phép khởi tạo đè lên database hệ thống '{dbName}'. Hãy dùng tên '{DefaultDatabaseName}'.");

        if (!SafeDatabaseNameRegex.IsMatch(dbName))
            throw new InvalidOperationException(
                $"Tên database '{dbName}' không hợp lệ. Chỉ dùng chữ cái không dấu, số và dấu gạch dưới (VD: {DefaultDatabaseName}).");
    }

    private static bool HasRequiredScripts(string databaseDir) =>
        File.Exists(Path.Combine(databaseDir, "scripts", "01_CreateDatabase_Tables.sql")) &&
        File.Exists(Path.Combine(databaseDir, "scripts", "02_CreateIndexes_Triggers.sql")) &&
        File.Exists(Path.Combine(databaseDir, "scripts", "03_StoredProcedures_Views.sql")) &&
        File.Exists(Path.Combine(databaseDir, "snapshots", "LatestData.sql"));

    private static List<(string Label, string Path)> BuildScriptPlan(string databaseDir)
    {
        var scriptsDir = Path.Combine(databaseDir, "scripts");
        var plan = new List<(string, string)>
        {
            ("Tạo cấu trúc 22 bảng (01_CreateDatabase_Tables.sql)", Path.Combine(scriptsDir, "01_CreateDatabase_Tables.sql")),
            ("Tạo chỉ mục & Triggers (02_CreateIndexes_Triggers.sql)", Path.Combine(scriptsDir, "02_CreateIndexes_Triggers.sql")),
            ("Tạo Views & Stored Procedures (03_StoredProcedures_Views.sql)", Path.Combine(scriptsDir, "03_StoredProcedures_Views.sql"))
        };

        var limitScript = Path.Combine(scriptsDir, "05_LimitRoomCapacity.sql");
        if (File.Exists(limitScript))
            plan.Add(("Áp dụng giới hạn sức chứa phòng (05_LimitRoomCapacity.sql)", limitScript));

        plan.Add(("Nạp dữ liệu bàn giao 12 tháng (LatestData.sql)", Path.Combine(databaseDir, "snapshots", "LatestData.sql")));

        var catalogScript = Path.Combine(scriptsDir, "08_CompleteAcademicCatalog2026.sql");
        if (File.Exists(catalogScript))
            plan.Add(("Đồng bộ danh mục Khoa/Ngành/Lớp 2026 (08_CompleteAcademicCatalog2026.sql)", catalogScript));

        return plan;
    }

    private static string RetargetDatabaseName(string sql, string dbName)
    {
        if (dbName.Equals(DefaultDatabaseName, StringComparison.OrdinalIgnoreCase))
            return sql;

        return sql
            .Replace($"N'{DefaultDatabaseName}'", $"N'{dbName}'", StringComparison.OrdinalIgnoreCase)
            .Replace($"[{DefaultDatabaseName}]", $"[{dbName}]", StringComparison.OrdinalIgnoreCase)
            .Replace($"CREATE DATABASE {DefaultDatabaseName};", $"CREATE DATABASE [{dbName}];", StringComparison.OrdinalIgnoreCase)
            .Replace($"USE {DefaultDatabaseName};", $"USE [{dbName}];", StringComparison.OrdinalIgnoreCase);
    }
}
