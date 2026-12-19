using System;
using System.Collections.Generic;
using System.IO;

namespace LMUSBTest.Services;

public static class AppPaths
{
    /// <summary>
    /// Windows: %APPDATA%\LMUSBTest, macOS: ~/Library/Application Support/LMUSBTest,
    /// Linux: ~/.config/LMUSBTest
    /// </summary>
    public static string DataFolder { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify),
        "LMUSBTest");

    public static string HistoryFile => Path.Combine(DataFolder, "history.json");

    /// <summary>Orte, an denen eine usb.ids-Datei liegen kann. Die erste vorhandene wird verwendet.</summary>
    public static IReadOnlyList<string> UsbIdsCandidates =>
    [
        Path.Combine(DataFolder, "usb.ids"),
        Path.Combine(AppContext.BaseDirectory, "usb.ids"),
        "/usr/share/hwdata/usb.ids",
        "/usr/share/misc/usb.ids",
        "/var/lib/usbutils/usb.ids"
    ];
}
