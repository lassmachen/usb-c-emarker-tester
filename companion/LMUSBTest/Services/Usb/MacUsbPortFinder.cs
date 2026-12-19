using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;

namespace LMUSBTest.Services.Usb;

/// <summary>Fragt die USB-Geräte samt zugehöriger /dev/cu.*-Ports über das Systemwerkzeug ioreg ab.</summary>
public sealed class MacUsbPortFinder : IUsbPortFinder
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(3);

    public IReadOnlyList<string> FindTesterPorts()
    {
        // -a: Ausgabe als XML-Plist, -r -c: nur USB-Geräte als Wurzeln, -l: mit allen Eigenschaften
        using var process = Process.Start(new ProcessStartInfo("/usr/sbin/ioreg", ["-a", "-l", "-r", "-c", "IOUSBHostDevice"])
        {
            RedirectStandardOutput = true,
            UseShellExecute = false
        }) ?? throw new InvalidOperationException("ioreg konnte nicht gestartet werden.");

        var output = process.StandardOutput.ReadToEndAsync();
        if (!output.Wait(Timeout))
        {
            process.Kill();
            throw new TimeoutException("ioreg antwortet nicht.");
        }
        return ParsePorts(output.Result);
    }

    public static IReadOnlyList<string> ParsePorts(string plist)
    {
        // Ohne USB-Geräte gibt ioreg gar nichts aus.
        if (string.IsNullOrWhiteSpace(plist))
            return [];

        using var reader = XmlReader.Create(new StringReader(plist),
            new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, CheckCharacters = false });
        var ports = new List<string>();
        Collect(XDocument.Load(reader).Root!, false, ports);
        // Geräte hinter einem Hub tauchen doppelt auf: unter dem Hub und als eigene Wurzel.
        return ports.Distinct().ToList();
    }

    /// <summary>Der Port steht in einem Knoten unterhalb des USB-Geräts, daher die Zugehörigkeit nach unten mitgeben.</summary>
    private static void Collect(XElement element, bool insideTester, List<string> ports)
    {
        if (element.Name == "dict")
        {
            insideTester |= TesterUsbIdentity.Matches(
                (int?)(long?)Value(element, "idVendor") ?? 0,
                (int?)(long?)Value(element, "idProduct") ?? 0,
                (string?)Value(element, "USB Product Name") ?? (string?)Value(element, "kUSBProductString"));

            if (insideTester && (string?)Value(element, "IOCalloutDevice") is { } port)
                ports.Add(port);
        }

        foreach (var child in element.Elements().Where(e => e.Name == "dict" || e.Name == "array" || e.Name == "plist"))
            Collect(child, insideTester, ports);
    }

    /// <summary>In einer Plist folgt der Wert als nächstes Element auf seinen Schlüssel.</summary>
    private static XElement? Value(XElement dict, string key) =>
        dict.Elements("key").FirstOrDefault(k => k.Value == key)?.ElementsAfterSelf().FirstOrDefault();
}
