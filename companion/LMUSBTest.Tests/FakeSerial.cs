using System.Collections.Concurrent;
using LMUSBTest.Services;
using LMUSBTest.Services.Usb;

namespace LMUSBTest.Tests;

/// <summary>Simulierte Ports für Tests ohne Hardware.</summary>
public sealed class FakeSerial : ISerialPortProvider
{
    private readonly ConcurrentDictionary<string, FakePort> _ports = new();

    public FakePort Plug(string name, string? repeat = null)
    {
        var port = new FakePort(repeat);
        _ports[name] = port;
        return port;
    }

    public void Unplug(string name)
    {
        if (_ports.TryRemove(name, out var port))
            port.Removed = true;
    }

    public IReadOnlyList<string> GetPortNames() => _ports.Keys.Order().ToList();

    public ISerialConnection Open(string portName) =>
        _ports.TryGetValue(portName, out var port) ? port.Open() : throw new FileNotFoundException(portName);
}

/// <summary>Simulierte USB-Erkennung; findet ohne Vorgabe nichts.</summary>
public sealed class FakeUsbPortFinder : IUsbPortFinder
{
    private int _calls;

    public volatile Func<IReadOnlyList<string>> Find = () => [];

    public int Calls => Volatile.Read(ref _calls);

    public IReadOnlyList<string> FindTesterPorts()
    {
        Interlocked.Increment(ref _calls);
        return Find();
    }
}

/// <param name="repeat">Text, den der Port bei jedem Lesen liefert, oder <c>null</c> für Stille.</param>
public sealed class FakePort(string? repeat)
{
    private int _open;
    private int _openCount;

    public volatile string? Repeat = repeat;
    public volatile bool Removed;
    public volatile bool Busy;
    public ManualResetEventSlim? BlockOpen;

    public int OpenCount => Volatile.Read(ref _openCount);
    public bool IsOpen => Volatile.Read(ref _open) == 1;

    public ISerialConnection Open()
    {
        Interlocked.Increment(ref _openCount);
        BlockOpen?.Wait();
        if (Busy || Interlocked.Exchange(ref _open, 1) == 1)
            throw new UnauthorizedAccessException();
        return new Connection(this);
    }

    private sealed class Connection(FakePort port) : ISerialConnection
    {
        public string Read()
        {
            if (port.Removed)
                throw new IOException("abgezogen");
            Thread.Sleep(5);
            return port.Repeat ?? "";
        }

        public void Dispose() => Volatile.Write(ref port._open, 0);
    }
}
