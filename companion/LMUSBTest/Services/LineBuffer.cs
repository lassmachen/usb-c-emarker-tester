using System.Collections.Generic;
using System.Text;

namespace LMUSBTest.Services;

/// <summary>Setzt beliebig gestückelte Textblöcke zu vollständigen Zeilen zusammen.</summary>
public sealed class LineBuffer
{
    // Schutz vor fremden Geräten, die endlos ohne Zeilenumbruch senden.
    private const int MaxLineLength = 1024;

    private readonly StringBuilder _pending = new();

    public IReadOnlyList<string> Append(string text)
    {
        var lines = new List<string>();
        foreach (var c in text)
        {
            if (c is '\r' or '\n')
            {
                if (_pending.Length > 0)
                    lines.Add(_pending.ToString());
                _pending.Clear();
            }
            else
            {
                if (_pending.Length >= MaxLineLength)
                    _pending.Clear();
                _pending.Append(c);
            }
        }
        return lines;
    }
}
