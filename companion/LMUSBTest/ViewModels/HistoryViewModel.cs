using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LMUSBTest.Models;
using LMUSBTest.Services;

namespace LMUSBTest.ViewModels;

/// <summary>Fragt nach einem Speicherort und schreibt die Datei. Liefert <c>false</c> bei Abbruch.</summary>
public delegate Task<bool> SaveTextFile(string suggestedName, string content);

public sealed partial class HistoryViewModel(HistoryStore store, VendorDatabase vendors, SaveTextFile saveFile) : ViewModelBase
{
    private static readonly TimeSpan SaveDelay = TimeSpan.FromMilliseconds(500);

    private CancellationTokenSource? _pendingSave;
    private bool _canSave;
    private bool _changedSinceStart;

    /// <summary>Neueste Einträge zuerst.</summary>
    public ObservableCollection<HistoryEntryViewModel> Entries { get; } = [];

    /// <summary>Rückmeldung zu Export oder Speicherfehlern.</summary>
    [ObservableProperty] public partial string? Message { get; private set; }

    public async Task LoadAsync()
    {
        try
        {
            foreach (var entry in await store.LoadAsync())
                Insert(entry);
            _canSave = true;
        }
        catch (Exception e)
        {
            // Nicht speichern, sonst würde der nur momentan unlesbare Verlauf überschrieben.
            Message = $"Verlauf nicht lesbar, neue Einträge werden nicht gespeichert: {e.Message}";
        }
    }

    public HistoryEntryViewModel Add(string data)
    {
        var entry = Insert(new HistoryEntry(DateTimeOffset.Now, data));
        SaveSoon();
        return entry;
    }

    /// <summary>
    /// Schreibt den aktuellen Stand sofort. Beim Beenden wird so auch ein noch laufender
    /// Schreibvorgang abgewartet.
    /// </summary>
    public async Task FlushAsync()
    {
        _pendingSave?.Cancel();
        if (!_changedSinceStart || !_canSave)
            return;
        await store.SaveAsync(Snapshot()).ConfigureAwait(false);
    }

    private HistoryEntryViewModel Insert(HistoryEntry entry)
    {
        var viewModel = new HistoryEntryViewModel(entry, vendors, SaveSoon);
        Entries.Insert(0, viewModel);
        ExportCommand.NotifyCanExecuteChanged();
        return viewModel;
    }

    /// <summary>Verzögert das Speichern, damit beim Tippen eines Namens nicht jeder Buchstabe schreibt.</summary>
    private async void SaveSoon()
    {
        _changedSinceStart = true;
        _pendingSave?.Cancel();
        var pending = _pendingSave = new CancellationTokenSource();
        try
        {
            await Task.Delay(SaveDelay, pending.Token);
            await FlushAsync();
        }
        catch (OperationCanceledException)
        {
            // Durch eine neuere Änderung oder das Beenden abgelöst.
        }
        catch (Exception e)
        {
            Trace.TraceError(e.ToString());
            Message = $"Verlauf konnte nicht gespeichert werden: {e.Message}";
        }
    }

    private List<HistoryEntry> Snapshot() => Entries.Reverse().Select(e => e.ToModel()).ToList();

    private bool CanExport => Entries.Count > 0;

    [RelayCommand(CanExecute = nameof(CanExport))]
    private async Task ExportAsync()
    {
        try
        {
            var csv = CsvExporter.Export(Snapshot(), vendors);
            if (await saveFile($"kabel-verlauf-{DateTime.Now:yyyy-MM-dd}.csv", csv))
                Message = $"{Entries.Count} Einträge exportiert.";
        }
        catch (Exception e)
        {
            Message = $"Export fehlgeschlagen: {e.Message}";
        }
    }
}
