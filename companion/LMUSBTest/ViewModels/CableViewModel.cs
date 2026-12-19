using System.Collections.Generic;
using System.Linq;
using LMUSBTest.Models;
using LMUSBTest.Services;

namespace LMUSBTest.ViewModels;

public sealed record LabeledValue(string Label, string Value);

/// <summary>Anzeigedaten des gerade erkannten Kabels.</summary>
public sealed class CableViewModel(CableInfo cable, VendorDatabase vendors, HistoryEntryViewModel entry) : ViewModelBase
{
    private static readonly string[] VdoNames = ["VDM-Header", "ID-Header", "Cert Stat", "Product VDO", "Cable VDO"];

    /// <summary>Zugehöriger Verlaufseintrag, damit sich das Kabel direkt benennen lässt.</summary>
    public HistoryEntryViewModel Entry { get; } = entry;

    public string Power { get; } = CableFormatter.Power(cable);

    public IReadOnlyList<LabeledValue> Badges { get; } =
    [
        new("Datenrate", CableFormatter.SpeedRate(cable)),
        new("Strom", CableFormatter.Current(cable)),
        new("Länge", CableFormatter.Length(cable)),
        new("Kabeltyp", CableFormatter.Type(cable))
    ];

    public IReadOnlyList<LabeledValue> Details { get; } =
    [
        new("Hersteller", CableFormatter.Vendor(cable, vendors)),
        new("USB-IF-zertifiziert", CableFormatter.Certification(cable)),
        new("USB-Standard", CableFormatter.SpeedName(cable)),
        new("Max. Spannung", CableFormatter.Voltage(cable)),
        new("Stecker", CableFormatter.Plug(cable))
    ];

    public IReadOnlyList<string> Hints { get; } = PlausibilityChecker.Check(cable);

    public IReadOnlyList<LabeledValue> RawData { get; } =
    [
        .. cable.Vdos.Select((vdo, i) => new LabeledValue(
            i < VdoNames.Length ? $"VDO{i}  {VdoNames[i]}" : $"VDO{i}", $"0x{vdo:X8}")),
        new("VID / PID", $"{CableFormatter.Hex(cable.VendorId)} / {CableFormatter.Hex(cable.ProductId)}"),
        new("Geräteversion", CableFormatter.DeviceVersion(cable)),
        new("Protokoll", CableFormatter.Revision(cable))
    ];
}
