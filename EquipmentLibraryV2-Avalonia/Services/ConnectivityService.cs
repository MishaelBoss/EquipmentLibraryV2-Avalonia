using Npgsql;
using Serilog;
using System.Net.Sockets;
using CommunityToolkit.Mvvm.Messaging;
using EquipmentLibraryV2_Avalonia.Infrastructure;
using EquipmentLibraryV2_Avalonia.Messages;
using EquipmentLibraryV2_Avalonia.Models;
using EquipmentLibraryV2_Avalonia.ViewModels.Components;

namespace EquipmentLibraryV2_Avalonia.Services;

internal static class ConnectivityService
{
    private static readonly Lock SyncRoot = new();
    private static readonly TimeSpan TcpTimeout = TimeSpan.FromSeconds(3);
    private static bool _lastReachable;
    private static long _lastCheckedUtcTicks;

    public static void RememberResult(bool connected)
    {
        lock (SyncRoot)
        {
            _lastReachable = connected;
            _lastCheckedUtcTicks = DateTime.UtcNow.Ticks;
        }
    }

    public static bool IsReachableRecently(TimeSpan within)
    {
        lock (SyncRoot)
        {
            return _lastReachable && DateTime.UtcNow.Ticks - _lastCheckedUtcTicks <= within.Ticks;
        }
    }

    public static async Task<bool> IsServerReachableAsync()
    {
        if (IsReachableRecently(TimeSpan.FromSeconds(60)))
            return true;

        var ok = await IsTcpReachableAsync(AppConfig.Ip, ParsePort(AppConfig.Port), TcpTimeout);
        RememberResult(ok);
        return ok;
    }

    private static bool IsConfigInvalid() =>
        string.IsNullOrWhiteSpace(AppConfig.Ip) ||
        string.IsNullOrWhiteSpace(AppConfig.Port) ||
        string.IsNullOrWhiteSpace(AppConfig.Database) ||
        string.IsNullOrWhiteSpace(AppConfig.User) ||
        string.IsNullOrWhiteSpace(AppConfig.Password);

    private static int ParsePort(string port) => int.TryParse(port, out var value) ? value : 5432;

    public static async Task<bool> ConnectivityChecker(bool showNotification = true)
    {
        if (IsConfigInvalid())
        {
            Log.Error("Database connection data is incomplete {PropertyValue0}", AppConfig.Database);
            return false;
        }

        var result = await CheckConnectionAsync(
            AppConfig.Ip,
            AppConfig.Port,
            AppConfig.Database,
            AppConfig.User,
            AppConfig.Password);

        var ok = result == ConnectionCheckResult.Success;

        if (!ok && showNotification)
        {
            WeakReferenceMessenger.Default.Send(
                new ShowOrHideNotification(
                    ErrorAction.Add,
                    new MessageUserControlViewModel
                    {
                        Type = NotificationType.Error,
                        Title = "Сервер PostgreSQL недоступен",
                        Object = "Запустите PostgreSQL, чтобы создать базу данных."
                    }));
        }

        return ok;
    }

    public static async Task<ConnectionCheckResult> CheckConnectionAsync(
        string host,
        string port,
        string database,
        string user,
        string password)
    {
        if (!await IsTcpReachableAsync(host, ParsePort(port), TcpTimeout))
            return ConnectionCheckResult.ServerUnreachable;

        return await TestPostgreSqlConnectionAsync(host, port, database, user, password)
            ? ConnectionCheckResult.Success
            : ConnectionCheckResult.DatabaseUnavailable;
    }

    private static async Task<bool> IsTcpReachableAsync(string host, int port, TimeSpan timeout)
    {
        using var tcp = new TcpClient();
        using var cts = new CancellationTokenSource(timeout);
        try
        {
            await tcp.ConnectAsync(host, port, cts.Token);
            Log.Information("TCP connect to ({Host},{Port}) succeeded", host, port);
            return tcp.Connected;
        }
        catch (OperationCanceledException)
        {
            Log.Warning("TCP connect to ({Host},{Port}) timed out after {TimeoutTotalSeconds:0}s", host, port, timeout.TotalSeconds);
            return false;
        }
        catch (Exception ex)
        {
            Log.Warning("TCP connect to ({Host},{Port}) failed: {ExMessage}", host, port, ex.Message);
            return false;
        }
    }

    private static async Task<bool> TestPostgreSqlConnectionAsync(
        string host,
        string port,
        string database,
        string user,
        string password)
    {
        try
        {
            var connString = AppConfig.BuildConnectionString(
                host,
                port,
                database,
                user,
                password,
                timeoutSeconds: 10,
                commandTimeoutSeconds: 10,
                maxPoolSize: 5);

            await using var connection = new NpgsqlConnection(connString);
            await connection.OpenAsync();

            await using var cmd = new NpgsqlCommand("SELECT 1", connection);
            Log.Information("PostgreSQL connection test successful, result {Result}", await cmd.ExecuteScalarAsync());
            return true;
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "PostgreSQL connection failed");
            return false;
        }
    }
}
