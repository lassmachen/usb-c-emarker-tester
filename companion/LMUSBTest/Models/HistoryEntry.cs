using System;

namespace LMUSBTest.Models;

/// <summary>
/// Gespeicherter Verlaufseintrag. Abgelegt wird nur die Rohzeile, die Werte werden beim Laden
/// neu dekodiert. So profitieren alte Einträge von späteren Verbesserungen am Parser.
/// </summary>
public sealed record HistoryEntry(DateTimeOffset Timestamp, string Data, string? Name = null);
