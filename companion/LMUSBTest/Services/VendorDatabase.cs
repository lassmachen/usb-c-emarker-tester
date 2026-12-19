using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;

namespace LMUSBTest.Services;

/// <summary>Ordnet USB-Hersteller-IDs Namen zu: eingebaute Tabelle, ergänzt um usb.ids.</summary>
public sealed class VendorDatabase
{
    // Nur eindeutig bekannte Einträge. Alles Weitere kommt aus der usb.ids-Datei.
    private static readonly Dictionary<ushort, string> BuiltIn = new()
    {
        [0x03F0] = "HP",
        [0x0451] = "Texas Instruments",
        [0x045E] = "Microsoft",
        [0x046D] = "Logitech",
        [0x0483] = "STMicroelectronics",
        [0x04B4] = "Cypress Semiconductor",
        [0x04E8] = "Samsung",
        [0x050D] = "Belkin",
        [0x054C] = "Sony",
        [0x057E] = "Nintendo",
        [0x05AC] = "Apple",
        [0x05E3] = "Genesys Logic",
        [0x0781] = "SanDisk",
        [0x0955] = "NVIDIA",
        [0x0B05] = "ASUS",
        [0x0BDA] = "Realtek",
        [0x12D1] = "Huawei",
        [0x1532] = "Razer",
        [0x17EF] = "Lenovo",
        [0x18D1] = "Google",
        [0x1A86] = "QinHeng Electronics (WCH)",
        [0x2109] = "VIA Labs",
        [0x2717] = "Xiaomi",
        [0x28DE] = "Valve",
        [0x291A] = "Anker",
        [0x413C] = "Dell",
        [0x8086] = "Intel",
        [0x8087] = "Intel"
    };

    private volatile Dictionary<ushort, string> _usbIds = [];

    public string? Find(ushort vendorId) =>
        BuiltIn.TryGetValue(vendorId, out var name) || _usbIds.TryGetValue(vendorId, out name) ? name : null;

    /// <summary>Lädt die erste lesbare Datei. Fehlt sie, bleibt es bei der eingebauten Tabelle.</summary>
    public void LoadUsbIds(IEnumerable<string> candidates)
    {
        foreach (var path in candidates.Where(File.Exists))
        {
            try
            {
                _usbIds = ParseUsbIds(File.ReadLines(path));
                return;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Trace.TraceWarning($"{path} nicht lesbar: {e.Message}");
            }
        }
    }

    /// <summary>
    /// Herstellerzeilen haben die Form "05ac  Apple, Inc." ohne Einrückung. Produkte sind
    /// eingerückt, andere Abschnitte beginnen mit einem Kürzel (z. B. "C 00").
    /// </summary>
    public static Dictionary<ushort, string> ParseUsbIds(IEnumerable<string> lines)
    {
        var vendors = new Dictionary<ushort, string>();
        foreach (var line in lines)
        {
            if (line.Length > 6 && line[4] == ' ' && line[5] == ' ' &&
                ushort.TryParse(line.AsSpan(0, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var id))
                vendors.TryAdd(id, line[6..].Trim());
        }
        return vendors;
    }
}
