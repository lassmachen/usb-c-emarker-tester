using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using LMUSBTest.Models;
using LMUSBTest.Services;

namespace LMUSBTest.ViewModels;

public enum TesterState { Waiting, Ready, NoMarker, Detected, Unreadable }

/// <param name="Name">Portname oder <c>null</c> für automatische Suche.</param>
public sealed record PortOption(string? Name)
{
    public override string ToString() => Name ?? "Automatisch";
}

public sealed partial class MainViewModel : ViewModelBase, IAsyncDisposable
{
    private readonly SerialService _serial;
    private readonly VendorDatabase _vendors;
    private readonly IReadOnlyList<string> _usbIdsCandidates;

    private string? _currentData;
    private int _invalidInRow;

    /// <param name="post">Führt eine Aktion im UI-Thread aus.</param>
    public MainViewModel(
        SerialService serial, VendorDatabase vendors, HistoryViewModel history,
        IReadOnlyList<string> usbIdsCandidates, Action<Action> post)
    {
        _serial = serial;
        _vendors = vendors;
        _usbIdsCandidates = usbIdsCandidates;
        History = history;
        Ports = [new PortOption(null)];
        SelectedPort = Ports[0];

        serial.StatusChanged += status => post(() => OnStatus(status));
        serial.LineReceived += line => post(() => OnLine(line));
    }

    public HistoryViewModel History { get; }

    public ObservableCollection<PortOption> Ports { get; }

    [ObservableProperty] public partial PortOption? SelectedPort { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText), nameof(StatusHelp), nameof(IsDetected), nameof(IsWaiting), nameof(IsUnreadable))]
    public partial TesterState State { get; private set; }

    /// <summary>Verbundener Port oder Problem mit dem manuell gewählten Port.</summary>
    [ObservableProperty] public partial string? ConnectionText { get; private set; }

    [ObservableProperty] public partial CableViewModel? Cable { get; private set; }

    public bool IsDetected => State == TesterState.Detected;
    public bool IsWaiting => State == TesterState.Waiting;
    public bool IsUnreadable => State == TesterState.Unreadable;

    public string StatusText => State switch
    {
        TesterState.Waiting => "Warte auf Tester",
        TesterState.Ready => "Bereit – Kabel einstecken",
        TesterState.NoMarker => "Kein E-Marker (oder Kabel drehen)",
        TesterState.Detected => "E-Marker erkannt",
        _ => "Antwort nicht lesbar"
    };

    public string StatusHelp => State switch
    {
        TesterState.Waiting => "Schließe den Tester per USB an. Der Port wird automatisch gefunden.",
        TesterState.Ready => "Stecke ein USB-C-Kabel in den Tester.",
        TesterState.NoMarker => "Steckt ein Kabel? Dann drehe den Stecker um 180°. Viele 60-W-Kabel haben keinen E-Marker.",
        TesterState.Detected => "",
        _ => "Der Tester liefert Daten, die sich nicht auswerten lassen. Stecke das Kabel neu ein."
    };

    /// <summary>Lädt Hersteller und Verlauf und startet danach die Port-Suche.</summary>
    public async Task StartAsync()
    {
        await Task.Run(() => _vendors.LoadUsbIds(_usbIdsCandidates));
        await History.LoadAsync();
        _serial.Start();
        await RefreshPortsAsync();
    }

    public async Task RefreshPortsAsync()
    {
        IReadOnlyList<string> names;
        try
        {
            names = await Task.Run(_serial.GetPortNames);
        }
        catch (Exception e)
        {
            Trace.TraceWarning($"Ports nicht lesbar: {e.Message}");
            return;
        }

        // Abgleichen statt neu füllen, sonst verliert die ComboBox ihre Auswahl.
        // Der gewählte Port bleibt in der Liste, auch wenn er gerade fehlt.
        foreach (var gone in Ports.Where(p => p.Name is not null && p != SelectedPort && !names.Contains(p.Name)).ToList())
            Ports.Remove(gone);
        foreach (var name in names.Where(n => Ports.All(p => p.Name != n)))
            Ports.Add(new PortOption(name));
    }

    public async ValueTask DisposeAsync()
    {
        await _serial.DisposeAsync().ConfigureAwait(false);
        await History.FlushAsync().ConfigureAwait(false);
    }

    partial void OnSelectedPortChanged(PortOption? value)
    {
        if (value is not null)
            _serial.SelectPort(value.Name);
    }

    private void OnStatus(SerialStatus status)
    {
        ConnectionText = status.Port is { } port ? $"Verbunden über {port}" : status.Problem;
        if (!status.IsConnected)
            ShowNoCable(TesterState.Waiting);
        else if (State == TesterState.Waiting)
            ShowNoCable(TesterState.Ready);
    }

    private void OnLine(string line)
    {
        var message = EMarkerParser.Parse(line);
        if (message is InvalidMessage invalid)
        {
            Trace.TraceInformation($"Zeile verworfen ({invalid.Reason}): {line}");
            // Eine einzelne gestörte Zeile ignorieren, erst wiederholte Fehler anzeigen.
            if (++_invalidInRow >= 2)
                ShowNoCable(TesterState.Unreadable);
            return;
        }

        _invalidInRow = 0;
        switch (message)
        {
            case ReadyMessage:
                ShowNoCable(TesterState.Ready);
                break;
            case NoMarkerMessage:
                ShowNoCable(TesterState.NoMarker);
                break;
            case CableMessage { Cable: var cable }:
                // Der Tester wiederholt die Antwort jede Sekunde; nur ein Wechsel zählt als neues Kabel.
                var data = line.Trim();
                if (_currentData == data)
                    return;
                _currentData = data;
                Cable = new CableViewModel(cable, _vendors, History.Add(data));
                State = TesterState.Detected;
                break;
        }
    }

    private void ShowNoCable(TesterState state)
    {
        _currentData = null;
        Cable = null;
        State = state;
    }
}
