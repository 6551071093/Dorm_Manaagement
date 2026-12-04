using System.Data;
using Microsoft.Data.SqlClient;

namespace QuanLyKyTucXa.Infrastructure.AdoNet;

/// <summary>
/// Lớp trợ giúp truy vấn SQL Server bằng ADO.NET thuần (SqlConnection, SqlCommand, SqlDataReader).
/// Phục vụ đối chiếu kỹ thuật với Entity Framework Core theo yêu cầu Chương 7.
/// </summary>
public sealed class AdoNetDatabaseHelper
{
    private readonly string _connectionString;

    public AdoNetDatabaseHelper(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new ArgumentException("Chuỗi kết nối CSDL không được để trống.", nameof(connectionString));
        _connectionString = connectionString;
    }

    public async Task<List<T>> QueryListAsync<T>(
        string commandText,
        CommandType commandType,
        Func<SqlDataReader, T> map,
        params SqlParameter[] parameters)
    {
        var results = new List<T>();
        await using var connection = new SqlConnection(_connectionString);
        await using var command = CreateCommand(connection, commandText, commandType, parameters);

        await connection.OpenAsync();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            results.Add(map(reader));
        }

        return results;
    }

    public async Task<T?> QuerySingleOrDefaultAsync<T>(
        string commandText,
        CommandType commandType,
        Func<SqlDataReader, T> map,
        params SqlParameter[] parameters)
    {
        await using var connection = new SqlConnection(_connectionString);
        await using var command = CreateCommand(connection, commandText, commandType, parameters);

        await connection.OpenAsync();
        await using var reader = await command.ExecuteReaderAsync(CommandBehavior.SingleRow);
        return await reader.ReadAsync() ? map(reader) : default;
    }

    public async Task<int> ExecuteNonQueryAsync(
        string commandText,
        CommandType commandType,
        params SqlParameter[] parameters)
    {
        await using var connection = new SqlConnection(_connectionString);
        await using var command = CreateCommand(connection, commandText, commandType, parameters);

        await connection.OpenAsync();
        return await command.ExecuteNonQueryAsync();
    }

    private static SqlCommand CreateCommand(
        SqlConnection connection,
        string commandText,
        CommandType commandType,
        SqlParameter[] parameters)
    {
        var command = new SqlCommand(commandText, connection)
        {
            CommandType = commandType
        };

        if (parameters.Length > 0)
            command.Parameters.AddRange(parameters);

        return command;
    }
}
