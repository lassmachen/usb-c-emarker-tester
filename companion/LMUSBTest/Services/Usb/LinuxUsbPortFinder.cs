using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace LMUSBTest.Services.Usb;

/// <summary>Liest die USB-Angaben aus sysfs.</summary>
public sealed class LinuxUsbPortFinder(string ttyClassPath = "/sys/class/tty") : IUsbPortFinder
{
    public IReadOnlyList<string> FindTesterPorts()
    {
        var ports = new List<string>();
        foreach (var tty in new DirectoryInfo(ttyClassPath).EnumerateDirectories("tty*"))
        {
            try
            {
                if (FindUsbDevice(tty) is { } device && IsTester(device))
                    ports.Add("/dev/" + tty.Name);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // Gerade abgezogen oder nicht lesbar: die übrigen Geräte trotzdem prüfen.
            }
        }
        return ports;
    }

    /// <summary>
    /// Die Einträge sind Links nach /sys/devices/.../1-2/1-2:1.0/tty/ttyACM0. Die USB-Angaben liegen
    /// je nach Treiber verschieden weit darüber, daher aufwärts bis zum ersten "idVendor" suchen.
    /// </summary>
    private static DirectoryInfo? FindUsbDevice(DirectoryInfo tty)
    {
        var folder = tty.ResolveLinkTarget(returnFinalTarget: true) as DirectoryInfo ?? tty;
        for (var current = folder.Parent; current is not null; current = current.Parent)
        {
            if (File.Exists(Path.Combine(current.FullName, "idVendor")))
                return current;
        }
        return null;
    }

    private static bool IsTester(DirectoryInfo device)
    {
        // "product" fehlt, wenn das Gerät keinen Namen meldet.
        string? Read(string name)
        {
            var path = Path.Combine(device.FullName, name);
            return File.Exists(path) ? File.ReadAllText(path).Trim() : null;
        }

        return int.TryParse(Read("idVendor"), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var vendorId)
               && int.TryParse(Read("idProduct"), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var productId)
               && TesterUsbIdentity.Matches(vendorId, productId, Read("product"));
    }
}
