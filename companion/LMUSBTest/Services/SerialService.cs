using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using LMUSBTest.Services.Usb;

namespace LMUSBTest.Services;

/// <param name="Port">Verbundener Port oder <c>null</c>, solange gesucht wird.</param>
/// <param name="Problem">Grund, warum der gewählte oder per USB erkannte Port nicht nutzbar ist.</param>
public sealed record SerialStatus(string? Port, string? Problem = null)
{
    public bool IsConnected => Port is not null;
}

public sealed record SerialTimings
{
    /// <summary>So lange wird ein Port bei der Suche abgehört (der Tester sendet jede Sekunde).</summary>
    public TimeSpan Listen { get; init; } = TimeSpan.FromSeconds(2.5);

    /// <summary>Obergrenze je Suchlauf, falls ein Treiber beim Öffnen hängt (z. B. Bluetooth).</summary>
    public TimeSpan Probe { get; init; } = TimeSpan.FromSeconds(6);

    /// <summary>So lange wird auf die USB-Angaben des Systems gewartet, danach werden die Ports abgehört.</summary>
    public TimeSpan UsbLookup { get; init; } = TimeSpan.FromSeconds(4);

    /// <summary>Pause zwischen zwei Suchläufen.</summary>
    public TimeSpan Poll { get; init; } = TimeSpan.FromSeconds(1);

    /// <summary>Ohne Tester-Zeile in dieser Zeit gilt die Verbindung als verloren.</summary>
    public TimeSpan Silence { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Ports ohne Tester werden so lange in Ruhe gelassen, denn jedes Öffnen schaltet DTR
    /// und kann z. B. einen Arduino neu starten.
    /// </summary>
    public TimeSpan SilentPortPause { get; init; } = TimeSpan.FromSeconds(30);
}

/// <summary>
/// Findet den Tester, liest seine Zeilen und sucht nach einem Abziehen automatisch neu.
/// Bevorzugt wird der Port mit den passenden USB-Angaben. Gibt es keinen, werden alle Ports abgehört.
/// Alle Events kommen von Hintergrund-Threads.
/// </summary>
public sealed class SerialService(ISerialPortProvider provider, IUsbPortFinder usbFinder, SerialTimings? timings = null) : IAsyncDisposable
{
    private sealed record Found(string Port, ISerialConnection Connection, LineBuffer Buffer, IReadOnlyList<string> FirstLines);

    private readonly SerialTimings _timings = timings ?? new SerialTimings();
    private readonly CancellationTokenSource _stop = new();
    private readonly Lock _gate = new();

    // Durch _gate geschützt:
    private readonly Dictionary<string, long> _silentSince = [];
    private readonly HashSet<string> _inProbe = [];
    private CancellationTokenSource _selection = new();
    private string? _manualPort;
    private string? _problem;

    // Nur vom Suchlauf benutzt:
    private IReadOnlyList<string>? _usbCheckedNames;
    private IReadOnlyList<string> _usbPorts = [];
    private Task<IReadOnlyList<string>>? _usbLookup;
    private bool _hasTarget;
    private SerialStatus? _lastStatus;
    private Task? _worker;

    public event Action<SerialStatus>? StatusChanged;
    public event Action<string>? LineReceived;

    public IReadOnlyList<string> GetPortNames() => provider.GetPortNames();

    public void Start() => _worker ??= Task.Run(RunAsync);

    /// <summary>Legt den Port fest; <c>null</c> schaltet zurück auf automatische Suche.</summary>
    public void SelectPort(string? portName)
    {
        CancellationTokenSource previous;
        lock (_gate)
        {
            if (_manualPort == portName)
                return;
            _manualPort = portName;
            _silentSince.Clear();
            previous = _selection;
            _selection = new CancellationTokenSource();
        }
        previous.Cancel();
    }

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        if (_worker is not null)
            await _worker;
    }

    private async Task RunAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            string? manualPort;
            CancellationToken selection;
            lock (_gate)
            {
                manualPort = _manualPort;
                selection = _selection.Token;
            }

            using var session = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token, selection);
            try
            {
                await RunSessionAsync(manualPort, session.Token);
            }
            catch (OperationCanceledException)
            {
                // Portauswahl geändert oder App wird beendet.
            }
        }
    }

    private async Task RunSessionAsync(string? manualPort, CancellationToken ct)
    {
        SetStatus(new SerialStatus(null));
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            var found = await SearchAsync(manualPort, ct);
            if (found is null)
            {
                string? problem;
                lock (_gate)
                    problem = _problem;
                SetStatus(new SerialStatus(null, _hasTarget ? problem : null));
                await Task.Delay(_timings.Poll, ct);
                continue;
            }

            SetStatus(new SerialStatus(found.Port));
            await RunBlocking(() => ReadUntilLost(found, ct));
            SetStatus(new SerialStatus(null));
            // Nach einem Verlust kann hinter demselben Portnamen ein anderes Gerät stecken.
            _usbCheckedNames = null;
        }
    }

    // ---- Suche ----

    /// <summary>
    /// Hört den gewählten oder per USB erkannten Port ab, sonst alle gleichzeitig.
    /// Der erste mit Tester-Zeile gewinnt.
    /// </summary>
    private async Task<Found?> SearchAsync(string? manualPort, CancellationToken ct)
    {
        var names = manualPort is not null ? [manualPort] : TryGetPortNames();
        var usbPorts = manualPort is null ? await FindByUsbAsync(names, ct) : [];
        _hasTarget = manualPort is not null || usbPorts.Count > 0;

        var candidates = GetCandidates(usbPorts.Count > 0 ? usbPorts : names);
        if (candidates.Count == 0)
            return null;

        using var search = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var token = search.Token;
        var listen = _hasTarget ? _timings.Silence : _timings.Listen;
        var result = new TaskCompletionSource<Found?>(TaskCreationOptions.RunContinuationsAsynchronously);

        var probes = candidates.Select(port => RunBlocking(() =>
        {
            var found = Probe(port, listen, token);
            // Zu spät (anderer Port war schneller oder Zeit abgelaufen): wieder freigeben.
            if (found is not null && !result.TrySetResult(found))
                Close(found.Connection);
        }));

        await Task.WhenAny(result.Task, Task.WhenAll(probes), Task.Delay(listen + _timings.Probe, token));
        result.TrySetResult(null);
        await search.CancelAsync();

        var winner = await result.Task;
        if (winner is not null && ct.IsCancellationRequested)
        {
            Close(winner.Connection);
            ct.ThrowIfCancellationRequested();
        }
        return winner;
    }

    /// <summary>
    /// Ports mit passenden USB-Angaben. Leer, wenn keiner passt oder die Abfrage scheitert.
    /// Abgefragt wird nur bei geänderter Portliste, denn WMI und ioreg sind vergleichsweise teuer.
    /// </summary>
    private async Task<IReadOnlyList<string>> FindByUsbAsync(IReadOnlyList<string> names, CancellationToken ct)
    {
        if (_usbCheckedNames is null || !names.SequenceEqual(_usbCheckedNames))
        {
            // Hängt eine frühere Abfrage noch, keine zweite starten.
            if (names.Count == 0 || _usbLookup is { IsCompleted: false })
                return [];

            _usbLookup = Task.Factory.StartNew(
                FindTesterPortsOrNone, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
            await Task.WhenAny(_usbLookup, Task.Delay(_timings.UsbLookup, ct));
            ct.ThrowIfCancellationRequested();
            if (!_usbLookup.IsCompleted)
                return [];

            _usbPorts = await _usbLookup;
            _usbCheckedNames = names;
        }
        return _usbPorts.Intersect(names).ToList();
    }

    private IReadOnlyList<string> FindTesterPortsOrNone()
    {
        try
        {
            return usbFinder.FindTesterPorts();
        }
        catch (Exception e)
        {
            Trace.TraceWarning($"USB-Angaben nicht lesbar, Ports werden abgehört: {e.Message}");
            return [];
        }
    }

    private List<string> GetCandidates(IReadOnlyList<string> names)
    {
        lock (_gate)
        {
            _problem = null;
            // Verschwundene Ports vergessen, damit sie nach dem Einstecken sofort geprüft werden.
            foreach (var gone in _silentSince.Keys.Except(names).ToList())
                _silentSince.Remove(gone);

            return names
                .Where(n => _hasTarget || !_silentSince.TryGetValue(n, out var since)
                                       || Stopwatch.GetElapsedTime(since) >= _timings.SilentPortPause)
                // Hängt ein Öffnen-Versuch noch im Treiber, keinen zweiten starten.
                .Where(_inProbe.Add)
                .ToList();
        }
    }

    private IReadOnlyList<string> TryGetPortNames()
    {
        try
        {
            return provider.GetPortNames();
        }
        catch (Exception e)
        {
            Trace.TraceWarning($"Ports nicht lesbar: {e.Message}");
            return [];
        }
    }

    private Found? Probe(string port, TimeSpan listen, CancellationToken ct)
    {
        ISerialConnection? connection = null;
        Found? found = null;
        try
        {
            connection = provider.Open(port);
            var buffer = new LineBuffer();
            var started = Stopwatch.GetTimestamp();
            while (!ct.IsCancellationRequested && Stopwatch.GetElapsedTime(started) < listen)
            {
                var lines = buffer.Append(connection.Read());
                if (lines.Any(EMarkerParser.IsTesterLine))
                    return found = new Found(port, connection, buffer, lines);
            }

            if (!ct.IsCancellationRequested)
            {
                lock (_gate)
                {
                    _silentSince[port] = Stopwatch.GetTimestamp();
                    _problem = $"{port}: keine Daten vom Tester";
                }
            }
        }
        catch (Exception e)
        {
            // Belegt, gerade abgezogen, keine Rechte ...: beim nächsten Suchlauf erneut versuchen.
            lock (_gate)
            {
                _problem = e is UnauthorizedAccessException
                    ? $"{port}: belegt oder kein Zugriff"
                    : $"{port}: nicht verfügbar";
            }
        }
        finally
        {
            if (found is null && connection is not null)
                Close(connection);
            lock (_gate)
                _inProbe.Remove(port);
        }
        return found;
    }

    // ---- Lesen ----

    private void ReadUntilLost(Found found, CancellationToken ct)
    {
        try
        {
            foreach (var line in found.FirstLines)
                LineReceived?.Invoke(line);

            var lastLine = Stopwatch.GetTimestamp();
            while (!ct.IsCancellationRequested && Stopwatch.GetElapsedTime(lastLine) < _timings.Silence)
            {
                foreach (var line in found.Buffer.Append(found.Connection.Read()))
                {
                    if (EMarkerParser.IsTesterLine(line))
                        lastLine = Stopwatch.GetTimestamp();
                    LineReceived?.Invoke(line);
                }
            }
        }
        catch (Exception e)
        {
            // Je nach Plattform wirft ein abgezogener Port unterschiedliche Exceptions.
            Trace.TraceInformation($"{found.Port} verloren: {e.Message}");
        }
        finally
        {
            Close(found.Connection);
        }
    }

    // ---- Hilfen ----

    private void SetStatus(SerialStatus status)
    {
        if (status == _lastStatus)
            return;
        _lastStatus = status;
        StatusChanged?.Invoke(status);
    }

    private static void Close(ISerialConnection connection)
    {
        try
        {
            connection.Dispose();
        }
        catch (Exception e)
        {
            // Schließen eines bereits abgezogenen Ports darf scheitern.
            Trace.TraceInformation($"Schließen fehlgeschlagen: {e.Message}");
        }
    }

    /// <summary>Eigener Thread, weil die Aufrufe lange blockieren und sonst den ThreadPool belegen.</summary>
    private static Task RunBlocking(Action action) =>
        Task.Factory.StartNew(action, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
}
