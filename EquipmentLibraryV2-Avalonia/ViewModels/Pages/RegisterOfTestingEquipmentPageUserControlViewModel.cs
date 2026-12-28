using System.Collections.ObjectModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Dapper;
using EquipmentLibraryV2_Avalonia.Helpers;
using EquipmentLibraryV2_Avalonia.Infrastructure;
using EquipmentLibraryV2_Avalonia.Messages;
using EquipmentLibraryV2_Avalonia.Models;
using EquipmentLibraryV2_Avalonia.Services;
using Npgsql;
using Serilog;

namespace EquipmentLibraryV2_Avalonia.ViewModels.Pages;

public partial class RegisterOfTestingEquipmentPageUserControlViewModel : ViewModelBase, IRecipient<RefreshDataMessage>, IDisposable
{
    [ObservableProperty] public partial string? SearchText { get; set; }
    [ObservableProperty] public partial ObservableCollection<EquipmentItem> EquipmentItems { get; set; } = [];
    [ObservableProperty] public partial bool IsLoading { get; set; }
    
    public bool IsEmpty => EquipmentItems.Count == 0 && !IsLoading;
    
    [RelayCommand]
    private async Task UpdateListEquipmentItems()
    {
        try
        {
            await LoadAllEquipmentsAsync();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error receiving data");
        }
    }

    [RelayCommand]
    private void DownloadPdf()
    {
        Log.Information("Download PDF (stub)");
    }

    [RelayCommand]
    private void DownloadExcel()
    {
        Log.Information("Download Excel (stub)");
    }

    partial void OnIsLoadingChanged(bool value) => OnPropertyChanged(nameof(IsEmpty));

    private readonly object _debounceLock = new();
    private CancellationTokenSource _debounceCts = new();
    
    partial void OnEquipmentItemsChanged(ObservableCollection<EquipmentItem> value)
    {
        value.CollectionChanged += (_, _) => OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(IsEmpty));
    }

    partial void OnSearchTextChanged(string? value) => _ = DebounceFilterChanged();
    
    public async void Receive(RefreshDataMessage message)
    {
        try
        {
            await RefreshDataAsync();
        }
        catch (Exception ex)
        {
            Log.Error("Произошел сбой: {ErrorMessage}", ex.Message);
        }
    }
    
    public RegisterOfTestingEquipmentPageUserControlViewModel()
    {
        Log.Information("RegisterOfTestingEquipmentPageUserControlViewModel created");
        
        IsActive = true;
        
        Task.Run(async () =>
        {
            Log.Debug("Initial data refresh started");
            await RefreshDataAsync();
            Log.Debug("Initial data refresh finished");
        });
    }

    private async Task DebounceFilterChanged()
    {
        CancellationToken token;
        lock (_debounceLock)
        {
            _debounceCts.Cancel();
            _debounceCts.Dispose();
            _debounceCts = new CancellationTokenSource();
            token = _debounceCts.Token;
        }
        
        try
        {
            await Task.Delay(300, token);
            Log.Debug("Filter changed, reloading data");
            
            if (!token.IsCancellationRequested)
            {
                await LoadAllEquipmentsAsync();
                Log.Debug("Equipment data reloaded after filter change");
            }
        }
        catch (OperationCanceledException)
        {
            Log.Debug("Filter debounce cancelled");
        }
    }

    private async Task RefreshDataAsync()
    {
        await LoadAllEquipmentsAsync();
    }

    private async Task LoadAllEquipmentsAsync()
    {
        if (!await ConnectivityService.IsServerReachableAsync())
            return;

        await Dispatcher.UIThread.InvokeAsync(() => IsLoading = true);

        try
        {
            await using var connection = new NpgsqlConnection(await AppConfig.ConnectionAsync());

            var sql = @"SELECT e.id, e.title, e.serial_number AS SerialNumber, e.model, e.inv_num AS InvNum,
                               e.equipment_type_id AS EquipmentTypeId, et.type AS EquipmentTypeName,
                               e.user_id AS UserId, u.login AS UserLogin
                        FROM public.equipment e
                        LEFT JOIN public.equipment_type et ON e.equipment_type_id = et.id
                        LEFT JOIN public.users u ON e.user_id = u.id
                        WHERE e.equipment_type_id = 2";
            
            if (!string.IsNullOrWhiteSpace(SearchText))
            {
                sql += " AND (e.title ILIKE @Search OR e.serial_number ILIKE @Search OR e.model ILIKE @Search OR e.inv_num ILIKE @Search)";
            }

            sql += " ORDER BY e.id DESC";

            var data = (await connection.QueryAsync<EquipmentItem>(sql, new
            {
                Search = $"%{SearchText}%"
            })).ToList();

            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                EquipmentItems.Clear();
                foreach (var item in data)
                {
                    EquipmentItems.Add(item);
                }
            });

            var count = data.Count;
            var dynamicText = count.ToQuantity("оборудование", "оборудования", "оборудования");
            Log.Information("Загружено {DynamicText} ИО (Испытательное оборудование)", dynamicText);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to load equipment items");
        }
        finally
        {
            await Dispatcher.UIThread.InvokeAsync(() => IsLoading = false);
        }
    }

    public void Dispose()
    {
        IsActive = false;
        
        lock (_debounceLock)
        {
            _debounceCts.Cancel();
            _debounceCts.Dispose();
        }
        
        GC.SuppressFinalize(this);
    }
}
