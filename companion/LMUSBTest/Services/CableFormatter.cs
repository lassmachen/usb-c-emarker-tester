using LMUSBTest.Models;

namespace LMUSBTest.Services;

/// <summary>Deutsche Anzeigetexte für dekodierte Kabeldaten (UI und CSV).</summary>
public static class CableFormatter
{
    public const string Unknown = "unbekannt";

    public static string Power(CableInfo c) => c.MaxPowerWatts is { } watts ? $"{watts} W" : "? W";

    public static string Current(CableInfo c) => c.MaxCurrentAmps is { } amps ? $"{amps} A" : Unknown;

    public static string Voltage(CableInfo c) => c.MaxVoltageVolts switch
    {
        null => Unknown,
        50 when c.IsEprCapable => "50 V (EPR, Betrieb mit 48 V)",
        { } volts => $"{volts} V"
    };

    public static string SpeedName(CableInfo c) => c.Speed switch
    {
        UsbSpeed.Usb20 => "USB 2.0",
        UsbSpeed.Usb32Gen1 => "USB 3.2 Gen1",
        UsbSpeed.Usb32Gen2 => "USB 3.2 Gen2 / USB4 Gen2",
        UsbSpeed.Usb4Gen3 => "USB4 Gen3",
        UsbSpeed.Usb4Gen4 => "USB4 Gen4",
        _ => Unknown
    };

    public static string SpeedRate(CableInfo c) => c.Speed switch
    {
        UsbSpeed.Usb20 => "480 Mbit/s",
        UsbSpeed.Usb32Gen1 => "5 Gbit/s",
        UsbSpeed.Usb32Gen2 => "10–20 Gbit/s",
        UsbSpeed.Usb4Gen3 => "40 Gbit/s",
        UsbSpeed.Usb4Gen4 => "80 Gbit/s",
        _ => Unknown
    };

    public static string Length(CableInfo c) => c.Length.Kind switch
    {
        LengthKind.Meters => $"~{c.Length.Meters} m",
        LengthKind.MoreThan7Meters => "> 7 m",
        LengthKind.Optical => "optisch",
        _ => Unknown
    };

    public static string Type(CableInfo c) => c.CableType switch
    {
        CableType.Passive => "passiv",
        CableType.Active => "aktiv",
        _ => Unknown
    };

    public static string Plug(CableInfo c) => c.PlugType == PlugType.UsbC ? "USB-C" : Unknown;

    public static string Revision(CableInfo c) => c.PdRevision switch
    {
        PdRevision.Pd20 => "PD 2.0",
        PdRevision.Pd3x => "PD 3.x",
        _ => Unknown
    };

    public static string Vendor(CableInfo c, VendorDatabase vendors) => c.VendorId switch
    {
        null => Unknown,
        0 => "nicht angegeben",
        { } vid => vendors.Find(vid) ?? $"VID {Hex(vid)}"
    };

    public static string Certification(CableInfo c) => c.CertificationId switch
    {
        null => Unknown,
        0 => "nein",
        { } id => $"ja (ID 0x{id:X})"
    };

    public static string Hex(ushort? value) => value is { } v ? $"0x{v:X4}" : Unknown;

    /// <summary>bcdDevice 0x0123 wird üblicherweise als "1.23" geschrieben.</summary>
    public static string DeviceVersion(CableInfo c) =>
        c.DeviceVersion is { } v ? $"{v >> 8:X}.{v & 0xFF:X2}" : Unknown;
}
