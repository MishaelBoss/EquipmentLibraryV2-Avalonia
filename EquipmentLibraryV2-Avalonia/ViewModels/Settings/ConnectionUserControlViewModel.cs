using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using EquipmentLibraryV2_Avalonia.Infrastructure;
using EquipmentLibraryV2_Avalonia.Messages;
using EquipmentLibraryV2_Avalonia.Models;
using EquipmentLibraryV2_Avalonia.Services;
using EquipmentLibraryV2_Avalonia.Services.Interfaces;
using EquipmentLibraryV2_Avalonia.Validators.Settings;
using EquipmentLibraryV2_Avalonia.ViewModels.Components;
using Serilog;

namespace EquipmentLibraryV2_Avalonia.ViewModels.Settings;

public partial class ConnectionUserControlViewModel: ViewModelBase, ISettingsPage
{
    private readonly AppSettings _settings;
    private string _originalIp;
    private string _originalPort;
    private string _originalDatabase;
    private string _originalUser;
    private string _originalPassword;
    
    [ObservableProperty] public partial string Ip { get; set; }
    [ObservableProperty] public partial string Port { get; set; }
    [ObservableProperty] public partial string Database { get; set; }
    [ObservableProperty] public partial string Password { get; set; }
    [ObservableProperty] public partial string User { get; set; }
    [ObservableProperty] public partial ConnectionTestStatusType TestStatus { get; set; } = ConnectionTestStatusType.Idle;
    [ObservableProperty] public partial bool IsTesting { get; set; }

    private static readonly IBrush StatusTestingBrush = new SolidColorBrush(Color.Parse("#F0A500"));
    private static readonly IBrush StatusSuccessBrush = new SolidColorBrush(Color.Parse("#28A745"));
    private static readonly IBrush StatusFailureBrush = new SolidColorBrush(Color.Parse("#E74C3C"));

    public bool StatusVisible => TestStatus != ConnectionTestStatusType.Idle;

    public string StatusText => TestStatus switch
    {
        ConnectionTestStatusType.Testing => "Проверка подключения...",
        ConnectionTestStatusType.Success => "Подключение к базе данных успешно",
        ConnectionTestStatusType.Failure => "Не удалось подключиться.",
        _ => string.Empty
    };

    public IBrush StatusBrush => TestStatus switch
    {
        ConnectionTestStatusType.Testing => StatusTestingBrush,
        ConnectionTestStatusType.Success => StatusSuccessBrush,
        ConnectionTestStatusType.Failure => StatusFailureBrush,
        _ => Brushes.Transparent
    };

    partial void OnTestStatusChanged(ConnectionTestStatusType value)
    {
        OnPropertyChanged(nameof(StatusVisible));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(StatusBrush));
    }

    public ConnectionUserControlViewModel(AppSettings settings)
    {
        _settings = settings;

        _originalIp = _settings.Ip;
        _originalPort = _settings.Port;
        _originalDatabase = _settings.Database;
        _originalUser = _settings.User;
        _originalPassword = _settings.Password;

        Ip = _settings.Ip;
        Port = _settings.Port;
        Database = _settings.Database;
        Password = _settings.Password;
        User = _settings.User;
    }

    [RelayCommand]
    public async Task TestConnection()
    {
        if (IsTesting)
        {
            return;
        }

        TestStatus = ConnectionTestStatusType.Testing;
        IsTesting = true;

        var ok = await ConnectivityChecker();

        TestStatus = ok ? ConnectionTestStatusType.Success : ConnectionTestStatusType.Failure;
        IsTesting = false;

        if (ok)
        {
            WeakReferenceMessenger.Default.Send(
                new ShowOrHideNotification(
                    ErrorAction.Add,
                    new MessageUserControlViewModel
                    {
                        Type = NotificationType.Success,
                        Title = "Подключение установлено",
                        Object = $"База данных: {Database}"
                    }));
        }

        Log.Information("Database connection check completed. Success={Success}", ok);
    }

    public async Task<bool> ConnectivityChecker()
    {
        var validator = new ConnectionValidator();
        var validationResult = await validator.ValidateAsync(this);

        if (!validationResult.IsValid)
        {
            var firstError = validationResult.Errors.First().ErrorMessage;
            Log.Error("Валидация настроек подключения не пройдена: {Error}", firstError);

            SendNotification(
                NotificationType.Warning,
                "Проверьте настройки подключения",
                firstError);

            return false;
        }

        var result = await ConnectivityService.CheckConnectionAsync(Ip, Port, Database, User, Password);

        return result switch
        {
            ConnectionCheckResult.Success => true,
            ConnectionCheckResult.ServerUnreachable => NotifyAndFail(
                "Сервер PostgreSQL недоступен",
                "Проверьте адрес, порт и доступность сервера. Убедитесь, что PostgreSQL запущен."),
            _ => NotifyAndFail(
                "Ошибка подключения к PostgreSQL",
                "Не удалось подключиться к базе данных. Проверьте настройки подключения и доступность сервера.")
        };
    }

    private static bool NotifyAndFail(string title, string message)
    {
        SendNotification(NotificationType.Error, title, message);
        return false;
    }

    private static void SendNotification(NotificationType type, string title, string message)
    {
        WeakReferenceMessenger.Default.Send(
            new ShowOrHideNotification(
                ErrorAction.Add,
                new MessageUserControlViewModel
                {
                    Type = type,
                    Title = title,
                    Object = message
                }));
    }

    public bool HasChanges =>
        Ip != _originalIp ||
        Port != _originalPort ||
        Database != _originalDatabase ||
        User != _originalUser ||
        Password != _originalPassword;

    public void Save()
    {
        _settings.Ip = Ip;
        _settings.Port = Port;
        _settings.Database = Database;
        _settings.User = User;
        _settings.Password = Password;

        AppConfig.ResetConnection();

        _originalIp = Ip;
        _originalPort = Port;
        _originalDatabase = Database;
        _originalUser = User;
        _originalPassword = Password;
    }
}