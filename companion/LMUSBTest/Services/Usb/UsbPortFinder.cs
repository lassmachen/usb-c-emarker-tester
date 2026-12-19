using System;
using System.Collections.Generic;

namespace LMUSBTest.Services.Usb;

/// <summary>Findet den Port des Testers über seine USB-Angaben, ohne einen Port zu öffnen.</summary>
public interface IUsbPortFinder
{
    /// <summary>
    /// Ports aller angeschlossenen Tester, sonst leer. Darf blockieren und Exceptions werfen;
    /// der SerialService weicht dann auf das Abhören der Ports aus.
    /// </summary>
    IReadOnlyList<string> FindTesterPorts();
}

/// <summary>USB-Kennung des Testers.</summary>
public static class TesterUsbIdentity
{
    public const int VendorId = 0x1A86;
    public const int ProductId = 0xFE0C;
    public const string ProductName = "LM USB-C Tester";

    /// <summary>VID/PID teilen sich mehrere WCH-Geräte, erst der Produktname ist eindeutig.</summary>
    public static bool Matches(int vendorId, int productId, string? productName) =>
        vendorId == VendorId && productId == ProductId && IsProductName(productName);

    public static bool IsProductName(string? productName) =>
        string.Equals(productName?.Trim(), ProductName, StringComparison.OrdinalIgnoreCase);
}

public static class UsbPortFinder
{
    public static IUsbPortFinder CreateForCurrentPlatform()
    {
        if (OperatingSystem.IsWindows())
            return new WindowsUsbPortFinder();
        if (OperatingSystem.IsLinux())
            return new LinuxUsbPortFinder();
        if (OperatingSystem.IsMacOS())
            return new MacUsbPortFinder();
        return new UnsupportedUsbPortFinder();
    }

    private sealed class UnsupportedUsbPortFinder : IUsbPortFinder
    {
        public IReadOnlyList<string> FindTesterPorts() => [];
    }
}
