using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using LMUSBTest.Models;

namespace LMUSBTest.Services;

/// <summary>Erzeugt CSV mit Semikolon als Trennzeichen, wie es ein deutsches Excel erwartet.</summary>
public static class CsvExporter
{
    private static readonly string[] Header =
    [
        "Zeitstempel", "Name", "Hersteller", "VID", "PID", "Zertifizierung", "Kabeltyp", "Datenrate",
        "Leistung (W)", "Spannung (V)", "Strom (A)", "EPR", "Länge", "PD-Version", "Rohdaten"
    ];

    public static string Export(IEnumerable<HistoryEntry> entries, VendorDatabase vendors)
    {
        var csv = new StringBuilder();
        AppendRow(csv, Header);
        foreach (var entry in entries)
        {
            var time = entry.Timestamp.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            var name = entry.Name ?? "";
            AppendRow(csv, EMarkerParser.ParseCable(entry.Data) is { } c
                ?
                [
                    time, name, CableFormatter.Vendor(c, vendors), CableFormatter.Hex(c.VendorId),
                    CableFormatter.Hex(c.ProductId), CableFormatter.Certification(c), CableFormatter.Type(c),
                    CableFormatter.SpeedName(c), Number(c.MaxPowerWatts), Number(c.MaxVoltageVolts),
                    Number(c.MaxCurrentAmps), c.IsEprCapable ? "ja" : "nein", CableFormatter.Length(c),
                    CableFormatter.Revision(c), entry.Data
                ]
                : [time, name, .. Enumerable.Repeat("", Header.Length - 3), entry.Data]);
        }
        return csv.ToString();
    }

    private static string Number(int? value) => value?.ToString(CultureInfo.InvariantCulture) ?? "";

    private static void AppendRow(StringBuilder csv, IEnumerable<string> fields) =>
        csv.AppendJoin(';', fields.Select(Escape)).Append("\r\n");

    private static string Escape(string field) =>
        field.AsSpan().IndexOfAny(";\"\r\n") >= 0 ? $"\"{field.Replace("\"", "\"\"")}\"" : field;
}
