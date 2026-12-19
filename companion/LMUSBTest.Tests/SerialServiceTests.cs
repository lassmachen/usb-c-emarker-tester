using System.Collections.Concurrent;
using LMUSBTest.Services;

namespace LMUSBTest.Tests;

public sealed class SerialServiceTests : IAsyncDisposable
{
    private static readonly SerialTimings Fast = new()
    {
        Listen = TimeSpan.FromMilliseconds(150),
        Probe = TimeSpan.FromMilliseconds(300),
        UsbLookup = TimeSpan.FromMilliseconds(200),
        Poll = TimeSpan.FromMilliseconds(20),
        Silence = TimeSpan.FromMilliseconds(300),
        SilentPortPause = TimeSpan.FromMinutes(10)
    };

    private readonly FakeSerial _serial = new();
    private readonly FakeUsbPortFinder _usb = new();
    private readonly ConcurrentQueue<string> _lines = new();
    private readonly SerialService _service;
    private volatile SerialStatus _status = new(null);

    public SerialServiceTests()
    {
        _service = new SerialService(_serial, _usb, Fast);
        _service.StatusChanged += s => _status = s;
        _service.LineReceived += _lines.Enqueue;
    }

    public ValueTask DisposeAsync() => _service.DisposeAsync();

    /// <summary>Wartet auf eine Bedingung; die Obergrenze greift nur im Fehlerfall.</summary>
    private static async Task Until(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (!condition())
            await Task.Delay(5, timeout.Token);
    }

    [Fact]
    public async Task Findet_Tester_zwischen_fremden_Ports()
    {
        var silent = _serial.Plug("COM1");
        var gps = _serial.Plug("COM2", "$GPGGA,1\r\n");
        _serial.Plug("COM3").Busy = true;
        var tester = _serial.Plug("COM4", "EM;NONE\r\n");
        _service.Start();

        await Until(() => _status.Port == "COM4" && _lines.Contains("EM;NONE"));
        await Until(() => !silent.IsOpen && !gps.IsOpen);
        Assert.True(tester.IsOpen);
        Assert.DoesNotContain("$GPGGA,1", _lines);
    }

    [Fact]
    public async Task Erste_Zeile_aus_der_Suche_geht_nicht_verloren()
    {
        _serial.Plug("COM4", "READY\r\n");
        _service.Start();
        await Until(() => _lines.Contains("READY"));
    }

    [Fact]
    public async Task Verbindet_nach_Abziehen_neu()
    {
        _serial.Plug("COM4", "EM;NONE\r\n");
        _service.Start();
        await Until(() => _status.IsConnected);

        _serial.Unplug("COM4");
        await Until(() => !_status.IsConnected);

        _serial.Plug("COM7", "EM;NONE\r\n");
        await Until(() => _status.Port == "COM7");
    }

    [Fact]
    public async Task Stille_gilt_als_Verbindungsverlust()
    {
        var port = _serial.Plug("COM4", "EM;NONE\r\n");
        _service.Start();
        await Until(() => _status.IsConnected);
        port.Repeat = null;
        await Until(() => !_status.IsConnected);
    }

    [Fact]
    public async Task Stummer_Port_wird_nicht_staendig_geoeffnet_aber_nach_Neueinstecken()
    {
        var silent = _serial.Plug("COM1");
        var busy = _serial.Plug("COM2");
        busy.Busy = true;
        _service.Start();

        // Der belegte Port dient als Takt: Er wird in jedem Suchlauf erneut versucht.
        await Until(() => busy.OpenCount >= 6);
        Assert.Equal(1, silent.OpenCount);

        _serial.Unplug("COM1");
        var count = busy.OpenCount;
        await Until(() => busy.OpenCount >= count + 2);
        _serial.Plug("COM1", "EM;NONE\r\n");
        await Until(() => _status.Port == "COM1");
    }

    [Fact]
    public async Task Haengender_Treiber_blockiert_die_Suche_nicht()
    {
        using var block = new ManualResetEventSlim();
        var hanging = _serial.Plug("COM1");
        hanging.BlockOpen = block;
        _service.Start();
        await Until(() => hanging.OpenCount == 1);

        _serial.Plug("COM4", "EM;NONE\r\n");
        await Until(() => _status.Port == "COM4");
        Assert.Equal(1, hanging.OpenCount);

        // Verspätet geöffneter Port muss wieder geschlossen werden.
        block.Set();
        await Until(() => !hanging.IsOpen);
    }

    [Fact]
    public async Task Manuelle_Auswahl_und_zurueck_zu_automatisch()
    {
        _serial.Plug("COM4", "EM;NONE\r\n");
        var other = _serial.Plug("COM5");
        other.Busy = true;
        _service.Start();
        await Until(() => _status.Port == "COM4");

        _service.SelectPort("COM5");
        await Until(() => _status is { IsConnected: false, Problem: not null });
        Assert.Contains("COM5: belegt", _status.Problem);

        other.Repeat = "EM;NONE\r\n";
        other.Busy = false;
        await Until(() => _status.Port == "COM5");

        _serial.Unplug("COM5");
        _service.SelectPort(null);
        await Until(() => _status.Port == "COM4");
    }

    [Fact]
    public async Task Per_Usb_erkannter_Port_wird_als_einziger_geoeffnet()
    {
        var arduino = _serial.Plug("COM1");
        _serial.Plug("COM6", "EM;NONE\r\n");
        _usb.Find = () => ["COM6"];
        _service.Start();
        await Until(() => _status.Port == "COM6");
        Assert.Equal(0, arduino.OpenCount);
    }

    [Fact]
    public async Task Belegter_Usb_Port_wird_gemeldet_und_weiter_versucht()
    {
        var other = _serial.Plug("COM1");
        var tester = _serial.Plug("COM6", "EM;NONE\r\n");
        tester.Busy = true;
        _usb.Find = () => ["COM6"];
        _service.Start();
        await Until(() => _status.Problem?.Contains("COM6: belegt") == true && tester.OpenCount >= 4);
        Assert.Equal(0, other.OpenCount);
        // Unveränderte Portliste: keine wiederholten Systemabfragen.
        Assert.Equal(1, _usb.Calls);

        tester.Busy = false;
        await Until(() => _status.Port == "COM6");
    }

    [Fact]
    public async Task Fehler_bei_Usb_Erkennung_fuehrt_zum_Abhoeren()
    {
        _serial.Plug("COM4", "EM;NONE\r\n");
        _usb.Find = () => throw new InvalidOperationException("WMI defekt");
        _service.Start();
        await Until(() => _status.Port == "COM4");
    }

    [Fact]
    public async Task Haengende_Usb_Erkennung_fuehrt_zum_Abhoeren()
    {
        using var block = new ManualResetEventSlim();
        _serial.Plug("COM4", "EM;NONE\r\n");
        _usb.Find = () =>
        {
            block.Wait();
            return [];
        };
        _service.Start();
        await Until(() => _status.Port == "COM4");
        block.Set();
    }

    [Fact]
    public async Task Nach_Verlust_wird_erneut_per_Usb_gesucht()
    {
        _serial.Plug("COM6", "EM;NONE\r\n");
        _usb.Find = () => ["COM6"];
        _service.Start();
        await Until(() => _status.Port == "COM6");

        var other = _serial.Plug("COM1");
        _usb.Find = () => ["COM9"];
        _serial.Unplug("COM6");
        _serial.Plug("COM9", "EM;NONE\r\n");
        await Until(() => _status.Port == "COM9");
        Assert.Equal(0, other.OpenCount);
    }

    [Fact]
    public async Task Beenden_gibt_den_Port_frei()
    {
        var port = _serial.Plug("COM4", "EM;NONE\r\n");
        _service.Start();
        await Until(() => _status.IsConnected);
        await _service.DisposeAsync();
        Assert.False(port.IsOpen);
    }

    [Fact]
    public void LineBuffer_setzt_Fragmente_zusammen()
    {
        var buffer = new LineBuffer();
        Assert.Empty(buffer.Append("EM;NO"));
        Assert.Equal(["EM;NONE", "READY"], buffer.Append("NE\r\nREADY\r"));
        Assert.Equal(["X"], buffer.Append("\nX\n"));
        Assert.Empty(buffer.Append(new string('a', 5000)));
    }
}
