using System;
using System.Collections.Generic;
using System.IO.Ports;
using System.Linq;
using System.Text;

namespace LMUSBTest.Services;

/// <summary>Geöffneter Port. Eigenes Interface, damit sich der SerialService ohne Hardware testen lässt.</summary>
public interface ISerialConnection : IDisposable
{
    /// <summary>
    /// Wartet kurz auf Daten und liefert sie, oder "" bei Zeitüberschreitung.
    /// Wirft eine Exception, wenn der Port nicht mehr verfügbar ist.
    /// </summary>
    string Read();
}

public interface ISerialPortProvider
{
    IReadOnlyList<string> GetPortNames();

    /// <summary>Öffnet den Port (blockierend, kann je nach Treiber dauern).</summary>
    ISerialConnection Open(string portName);
}

/// <summary>Implementierung auf Basis von System.IO.Ports (Windows, macOS, Linux).</summary>
public sealed class SerialPortProvider : ISerialPortProvider
{
    private const int BaudRate = 115200;
    private const int ReadTimeoutMs = 250;

    public IReadOnlyList<string> GetPortNames()
    {
        IEnumerable<string> names = SerialPort.GetPortNames();
        // macOS führt jeden Port doppelt. "/dev/tty.*" blockiert beim Öffnen, bis ein
        // Trägersignal anliegt, daher nur die "/dev/cu.*"-Variante verwenden.
        if (OperatingSystem.IsMacOS())
            names = names.Where(n => n.StartsWith("/dev/cu.", StringComparison.Ordinal));
        return names.Distinct().OrderBy(n => n.Length).ThenBy(n => n, StringComparer.Ordinal).ToList();
    }

    public ISerialConnection Open(string portName)
    {
        var port = new SerialPort(portName, BaudRate)
        {
            ReadTimeout = ReadTimeoutMs,
            // Viele CDC-Geräte senden erst, wenn der Host DTR setzt.
            DtrEnable = true,
            RtsEnable = true
        };
        try
        {
            port.Open();
            return new Connection(port);
        }
        catch
        {
            port.Dispose();
            throw;
        }
    }

    private sealed class Connection(SerialPort port) : ISerialConnection
    {
        private readonly byte[] _buffer = new byte[1024];

        public string Read()
        {
            try
            {
                var count = port.Read(_buffer, 0, _buffer.Length);
                return Encoding.ASCII.GetString(_buffer, 0, count);
            }
            catch (TimeoutException)
            {
                return "";
            }
        }

        public void Dispose() => port.Dispose();
    }
}
