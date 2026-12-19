using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using LMUSBTest.Models;

namespace LMUSBTest.Services;

/// <summary>Lädt und speichert den Verlauf als JSON-Datei.</summary>
public sealed class HistoryStore(string path)
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        // Umlaute lesbar ablegen. Die Datei wird nie in HTML eingebettet.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly SemaphoreSlim _writeLock = new(1, 1);

    public async Task<IReadOnlyList<HistoryEntry>> LoadAsync()
    {
        if (!File.Exists(path))
            return [];
        try
        {
            await using var stream = File.OpenRead(path);
            var entries = await JsonSerializer.DeserializeAsync<List<HistoryEntry?>>(stream, Options).ConfigureAwait(false);
            return entries?.OfType<HistoryEntry>().Where(e => e.Data is not null).ToList() ?? [];
        }
        catch (JsonException)
        {
            // Beschädigte Datei zur Seite legen statt sie beim nächsten Speichern zu überschreiben.
            File.Move(path, $"{path}.defekt-{DateTime.Now:yyyyMMdd-HHmmss}", overwrite: true);
            return [];
        }
    }

    public async Task SaveAsync(IReadOnlyList<HistoryEntry> entries)
    {
        await _writeLock.WaitAsync().ConfigureAwait(false);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            // Erst vollständig schreiben, dann ersetzen: Ein Abbruch zerstört den alten Stand nicht.
            var temp = path + ".tmp";
            await File.WriteAllTextAsync(temp, JsonSerializer.Serialize(entries, Options)).ConfigureAwait(false);
            File.Move(temp, path, overwrite: true);
        }
        finally
        {
            _writeLock.Release();
        }
    }
}
