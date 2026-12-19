using LMUSBTest.Models;
using LMUSBTest.Services;

namespace LMUSBTest.Tests;

public sealed class DataTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("lmusbtest").FullName;
    private string HistoryPath => Path.Combine(_folder, "unter", "history.json");

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public async Task Verlauf_bleibt_beim_Speichern_und_Laden_gleich()
    {
        var store = new HistoryStore(HistoryPath);
        Assert.Empty(await store.LoadAsync());
        HistoryEntry[] entries =
        [
            new(DateTimeOffset.Now, EMarkerParserTests.Apple, "Büro \"weiß\""),
            new(DateTimeOffset.Now, EMarkerParserTests.Ugreen)
        ];
        await store.SaveAsync(entries);
        Assert.Equal(entries, await store.LoadAsync());
    }

    [Fact]
    public async Task Beschaedigter_Verlauf_wird_gesichert()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(HistoryPath)!);
        await File.WriteAllTextAsync(HistoryPath, "[{ kaputt");
        Assert.Empty(await new HistoryStore(HistoryPath).LoadAsync());
        var backup = Assert.Single(Directory.GetFiles(Path.GetDirectoryName(HistoryPath)!, "*.defekt-*"));
        Assert.Equal("[{ kaputt", await File.ReadAllTextAsync(backup));
    }

    [Fact]
    public void Csv_enthaelt_dekodierte_Werte_und_maskiert_Sonderzeichen()
    {
        var time = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
        var csv = CsvExporter.Export(
            [new(time, EMarkerParserTests.Apple, "A;\"B\""), new(time, "Müll")], new VendorDatabase());
        var rows = csv.Split("\r\n");
        Assert.StartsWith("Zeitstempel;Name;Hersteller;", rows[0]);
        Assert.Equal(
            "2026-01-02 03:04:05;\"A;\"\"B\"\"\";Apple;0x05AC;0x1781;ja (ID 0xA26);passiv;USB 2.0;100;20;5;nein;~2 m;PD 2.0;" +
            $"\"{EMarkerParserTests.Apple}\"", rows[1]);
        Assert.Equal(rows[0].Count(c => c == ';'), rows[2].Count(c => c == ';'));
        Assert.EndsWith(";Müll", rows[2]);
    }

    [Fact]
    public void UsbIds_liest_nur_Hersteller()
    {
        var vendors = VendorDatabase.ParseUsbIds(
            ["# Kommentar", "", "1234  Beispiel GmbH", "\t0001  Produkt", "C 00  Klasse", "HUT 01  Tabelle"]);
        Assert.Equal("Beispiel GmbH", Assert.Single(vendors).Value);
    }

    [Fact]
    public void Hersteller_aus_Tabelle_und_Datei()
    {
        var database = new VendorDatabase();
        Assert.Equal("Apple", database.Find(0x05AC));
        Assert.Null(database.Find(0x1234));

        var file = Path.Combine(_folder, "usb.ids");
        File.WriteAllText(file, "1234  Beispiel GmbH\n05ac  Apple, Inc.\n");
        database.LoadUsbIds([Path.Combine(_folder, "fehlt"), file]);
        Assert.Equal("Beispiel GmbH", database.Find(0x1234));
        Assert.Equal("Apple", database.Find(0x05AC));
    }
}
