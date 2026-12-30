// DbHelper.cs

using System.Data;
using Dapper;
using Microsoft.Data.SqlClient;
using TorcyApp.Config;

namespace TorcyApp.Helpers;

public static class DbHelper
{
    public static SqlConnection Connect(string? connStr = null)
        => new(connStr ?? AppSession.ConnectionString);

    public static async Task<IEnumerable<T>> QuerySpAsync<T>(
        string sp, object? param = null, string? connStr = null)
    {
        await using var cn = Connect(connStr);
        return await cn.QueryAsync<T>(sp, param,
            commandType: CommandType.StoredProcedure);
    }

    public static async Task<T?> QuerySpFirstAsync<T>(
        string sp, object? param = null, string? connStr = null)
    {
        await using var cn = Connect(connStr);
        return await cn.QueryFirstOrDefaultAsync<T>(sp, param,
            commandType: CommandType.StoredProcedure);
    }

    public static async Task<IEnumerable<T>> QuerySqlAsync<T>(
        string sql, object? param = null, string? connStr = null)
    {
        await using var cn = Connect(connStr);
        return await cn.QueryAsync<T>(sql, param);
    }

    public static async Task<int> ExecSpAsync(
        string sp, object? param = null, string? connStr = null)
    {
        await using var cn = Connect(connStr);
        return await cn.ExecuteAsync(sp, param,
            commandType: CommandType.StoredProcedure);
    }

    // Devuelve el primer resultado del SP (usado para sp_txn_venta, sp_txn_compra)
    public static async Task<T?> ExecSpReturnAsync<T>(
        string sp, object? param = null, string? connStr = null)
    {
        await using var cn = Connect(connStr);
        return await cn.QueryFirstOrDefaultAsync<T>(sp, param,
            commandType: CommandType.StoredProcedure);
    }

    public static async Task<(bool ok, string? error)> TestWithErrorAsync(string connStr)
    {
        try
        {
            await using var cn = new SqlConnection(connStr);
            await cn.OpenAsync();
            return (true, null);
        }
        catch (Exception ex) { return (false, ex.Message); }
    }

    public static async Task<bool> TestAsync(string connStr)
    {
        try
        {
            await using var cn = new SqlConnection(connStr);
            await cn.OpenAsync();
            return true;
        }
        catch { return false; }
    }

    // Verifica CENTRAL y actualiza AppSession.ModoOffline
    public static async Task<bool> VerificarCentralAsync(string centralConnStr)
    {
        var disponible = await TestAsync(centralConnStr);
        AppSession.ModoOffline = !disponible;
        return disponible;
    }
}
