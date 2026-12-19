using System;
using CommunityToolkit.Mvvm.ComponentModel;
using LMUSBTest.Models;
using LMUSBTest.Services;

namespace LMUSBTest.ViewModels;

public sealed partial class HistoryEntryViewModel : ViewModelBase
{
    private readonly HistoryEntry _entry;
    private readonly Action? _changed;

    public HistoryEntryViewModel(HistoryEntry entry, VendorDatabase vendors, Action changed)
    {
        _entry = entry;
        Name = entry.Name ?? "";
        // Erst danach setzen, damit die Zuweisung oben nicht als Änderung zählt.
        _changed = changed;
        Time = entry.Timestamp.ToLocalTime().ToString("dd.MM.yyyy HH:mm");
        var cable = EMarkerParser.ParseCable(entry.Data);
        Power = cable is null ? "–" : CableFormatter.Power(cable);
        Summary = cable is null
            ? "Daten nicht lesbar"
            : $"{CableFormatter.SpeedRate(cable)} · {CableFormatter.Length(cable)} · Hersteller {CableFormatter.Vendor(cable, vendors)}";
    }

    public string Time { get; }
    public string Power { get; }
    public string Summary { get; }

    [ObservableProperty] public partial string Name { get; set; }

    partial void OnNameChanged(string value) => _changed?.Invoke();

    public HistoryEntry ToModel() => _entry with { Name = string.IsNullOrWhiteSpace(Name) ? null : Name.Trim() };
}
