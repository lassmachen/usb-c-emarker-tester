using System;
using System.Collections.Generic;
using System.Linq;
using System.Management;
using System.Runtime.Versioning;
using System.Text.RegularExpressions;

namespace LMUSBTest.Services.Usb;

/// <summary>Sucht per WMI nach der Hardware-ID und prüft die vom Bus gemeldete Gerätebeschreibung.</summary>
[SupportedOSPlatform("windows")]
public sealed partial class WindowsUsbPortFinder : IUsbPortFinder
{
    private const string BusDescriptionKey = "DEVPKEY_Device_BusReportedDeviceDesc";
    private const string ParentKey = "DEVPKEY_Device_Parent";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(3);

    public IReadOnlyList<string> FindTesterPorts()
    {
        var prefix = $@"USB\\VID_{TesterUsbIdentity.VendorId:X4}&PID_{TesterUsbIdentity.ProductId:X4}";
        var ports = new List<string>();

        using var searcher = new ManagementObjectSearcher(
            new ManagementScope(),
            new ObjectQuery($"SELECT DeviceID, Name FROM Win32_PnPEntity WHERE DeviceID LIKE '{prefix}%'"),
            new EnumerationOptions { Timeout = Timeout });
        using var devices = searcher.Get();
        foreach (var device in devices.Cast<ManagementObject>())
        {
            using (device)
            {
                if (ParsePortName(device["Name"] as string) is { } port && HasProductName(device))
                    ports.Add(port);
            }
        }
        return ports;
    }

    /// <summary>Der Anzeigename endet auf den Port, z. B. "Serielles USB-Gerät (COM6)".</summary>
    public static string? ParsePortName(string? deviceName) =>
        PortNameRegex().Match(deviceName ?? "") is { Success: true } match ? match.Groups[1].Value : null;

    private static bool HasProductName(ManagementObject device)
    {
        var properties = ReadProperties(device, BusDescriptionKey, ParentKey);
        if (TesterUsbIdentity.IsProductName(properties.GetValueOrDefault(BusDescriptionKey)))
            return true;

        // Bei Geräten mit mehreren Schnittstellen (&MI_00) steht der Produktname nur am USB-Gerät darüber.
        if (properties.GetValueOrDefault(ParentKey) is not { } parentId)
            return false;
        using var parent = new ManagementObject(
            $"Win32_PnPEntity.DeviceID=\"{parentId.Replace(@"\", @"\\").Replace("\"", "\\\"")}\"");
        return TesterUsbIdentity.IsProductName(
            ReadProperties(parent, BusDescriptionKey).GetValueOrDefault(BusDescriptionKey));
    }

    private static Dictionary<string, string> ReadProperties(ManagementObject device, params string[] keys)
    {
        using var input = device.GetMethodParameters("GetDeviceProperties");
        input["devicePropertyKeys"] = keys;
        using var output = device.InvokeMethod("GetDeviceProperties", input, new InvokeMethodOptions { Timeout = Timeout });

        var result = new Dictionary<string, string>();
        foreach (var property in output?["deviceProperties"] as ManagementBaseObject[] ?? [])
        {
            using (property)
            {
                // Nicht vorhandene Eigenschaften kommen ohne das Feld "Data" zurück.
                var data = property.Properties.Cast<PropertyData>().FirstOrDefault(p => p.Name == "Data")?.Value;
                if (property["KeyName"] is string key && data is string value)
                    result[key] = value;
            }
        }
        return result;
    }

    [GeneratedRegex(@"\((COM\d+)\)\s*$")]
    private static partial Regex PortNameRegex();
}
