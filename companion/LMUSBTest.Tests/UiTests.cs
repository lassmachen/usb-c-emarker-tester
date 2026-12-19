using System.Collections.Concurrent;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using LMUSBTest.Services;
using LMUSBTest.ViewModels;
using LMUSBTest.Views;

namespace LMUSBTest.Tests;

/// <summary>
/// Spielt die ganze App ohne Hardware und ohne Bildschirm durch: simulierter Port bis Fensterinhalt.
/// Ist LMUSBTEST_SCREENSHOTS auf einen Ordner gesetzt, werden dort Bilder der Zustände abgelegt.
/// </summary>
public sealed class UiTests : IDisposable
{
    private static readonly string? ScreenshotFolder = Environment.GetEnvironmentVariable("LMUSBTEST_SCREENSHOTS");
    private readonly string _folder = Directory.CreateTempSubdirectory("lmusbtest").FullName;

    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .UseSkia()
        .UseHarfBuzz()
        .WithInterFont()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public async Task Ablauf_vom_Anschliessen_bis_zum_Abziehen()
    {
        using var session = HeadlessUnitTestSession.StartNew(typeof(UiTests));
        await session.Dispatch(RunAsync, CancellationToken.None);
    }

    private async Task<bool> RunAsync()
    {
        var serial = new FakeSerial();
        var store = new HistoryStore(Path.Combine(_folder, "history.json"));
        var vendors = new VendorDatabase();
        string? exported = null;
        var history = new HistoryViewModel(store, vendors, (_, content) =>
        {
            exported = content;
            return Task.FromResult(true);
        });
        var timings = new SerialTimings { Poll = TimeSpan.FromMilliseconds(20), Silence = TimeSpan.FromSeconds(1) };
        var vm = new MainViewModel(
            new SerialService(serial, new FakeUsbPortFinder(), timings), vendors, history, [], a => Dispatcher.UIThread.Post(a));
        var window = new MainWindow { DataContext = vm };
        window.Show();
        await vm.StartAsync();

        Assert.Equal("Warte auf Tester", vm.StatusText);
        Capture(window, "1-warten");
        Assert.False(history.ExportCommand.CanExecute(null));

        var port = serial.Plug("COM4", "READY\r\n");
        await Until(() => vm.StatusText == "Bereit – Kabel einstecken");
        Assert.Equal("Verbunden über COM4", vm.ConnectionText);

        port.Repeat = "EM;NONE\r\n";
        await Until(() => vm.StatusText == "Kein E-Marker (oder Kabel drehen)");
        Capture(window, "2-kein-emarker");

        await ShowCable(EMarkerParserTests.Apple, "100 W", "3-apple");
        Assert.Contains("Apple", Texts(window));
        vm.Cable!.Entry.Name = "Schreibtisch";

        port.Repeat = "EM;NONE\r\n";
        await Until(() => vm.Cable is null);
        await ShowCable(EMarkerParserTests.Ugreen, "100 W", "4-ugreen");

        // Direkter Wechsel ohne "NONE" dazwischen, danach ein 240-W- und ein reserviertes Kabel.
        await ShowCable(EMarkerParserTests.Essager, "100 W", "5-essager");
        await ShowCable("EM;FF00A041;20001234;00000001;00010100;000A2644", "240 W", "6-epr");
        await ShowCable("EM;FF00E041;FFFFFFFF;00000000;FFFFFFFF;FFFFFFFF", "? W", "7-reserviert");

        var expander = window.GetVisualDescendants().OfType<Expander>().Single();
        expander.IsExpanded = true;
        Dispatcher.UIThread.RunJobs();
        window.GetVisualDescendants().OfType<CableView>().Single()
            .FindDescendantOfType<ScrollViewer>()!.ScrollToEnd();
        Capture(window, "8-rohdaten");
        Assert.Contains("0xFF00E041", Texts(window));

        // Der Tester hat jede Zeile vielfach wiederholt, der Verlauf enthält jedes Kabel genau einmal.
        Assert.Equal(5, history.Entries.Count);
        window.GetVisualDescendants().OfType<TabControl>().Single().SelectedIndex = 1;
        Capture(window, "9-verlauf");
        Assert.Contains("240 W", Texts(window));

        await history.ExportCommand.ExecuteAsync(null);
        Assert.Contains("Schreibtisch;Apple;0x05AC", exported);

        port.Repeat = "EM;FF00A081\r\n";
        await Until(() => vm.StatusText == "Antwort nicht lesbar");

        serial.Unplug("COM4");
        await Until(() => vm.StatusText == "Warte auf Tester");
        Assert.Null(vm.Cable);

        await vm.DisposeAsync();
        var saved = await store.LoadAsync();
        Assert.Equal(5, saved.Count);
        Assert.Equal("Schreibtisch", saved[0].Name);
        window.Close();
        return true;

        async Task ShowCable(string line, string power, string screenshot)
        {
            port.Repeat = line + "\r\n";
            await Until(() => history.Entries.FirstOrDefault()?.ToModel().Data == line);
            Assert.Equal("E-Marker erkannt", vm.StatusText);
            Capture(window, screenshot);
            Assert.Contains(power, Texts(window));
        }
    }

    [Fact]
    public async Task Tabwechsel_unterbricht_die_Anzeige_nicht()
    {
        using var session = HeadlessUnitTestSession.StartNew(typeof(UiTests));
        await session.Dispatch(async () =>
        {
            var serial = new FakeSerial();
            var vendors = new VendorDatabase();
            var history = new HistoryViewModel(
                new HistoryStore(Path.Combine(_folder, "history.json")), vendors, (_, _) => Task.FromResult(false));
            await using var vm = new MainViewModel(
                new SerialService(serial, new FakeUsbPortFinder()), vendors, history, [], a => Dispatcher.UIThread.Post(a));
            var window = new MainWindow { DataContext = vm };
            window.Show();
            await vm.StartAsync();
            var tabs = window.GetVisualDescendants().OfType<TabControl>().Single();
            var port = serial.Plug("COM4", EMarkerParserTests.Apple + "\r\n");
            await Until(() => vm.IsDetected);
            Dispatcher.UIThread.RunJobs();
            Assert.Contains("Apple", VisibleTexts(window));

            // Wechsel mit eingestecktem Kabel, danach muss jeder Zustand wieder ankommen.
            for (var round = 0; round < 3; round++)
            {
                SelectTab(1);
                SelectTab(0);
                Assert.Contains("Apple", VisibleTexts(window));

                port.Repeat = "EM;NONE\r\n";
                await Until(() => vm.State == TesterState.NoMarker);
                Dispatcher.UIThread.RunJobs();
                Assert.Contains(vm.StatusHelp, VisibleTexts(window));
                Assert.DoesNotContain("Apple", VisibleTexts(window));

                SelectTab(1);
                SelectTab(0);
                port.Repeat = EMarkerParserTests.Apple + "\r\n";
                await Until(() => vm.IsDetected);
                Dispatcher.UIThread.RunJobs();
                Assert.Contains("Apple", VisibleTexts(window));
            }
            window.Close();
            return true;

            void SelectTab(int index)
            {
                tabs.SelectedIndex = index;
                Dispatcher.UIThread.RunJobs();
            }
        }, CancellationToken.None);
    }

    [Fact]
    public async Task Geloeschter_Name_wird_gespeichert()
    {
        var store = new HistoryStore(Path.Combine(_folder, "history.json"));
        var history = new HistoryViewModel(store, new VendorDatabase(), (_, _) => Task.FromResult(false));
        await history.LoadAsync();
        var entry = history.Add(EMarkerParserTests.Apple);
        entry.Name = "A";
        await history.FlushAsync();
        Assert.Equal("A", Assert.Single(await store.LoadAsync()).Name);
        entry.Name = "";
        await history.FlushAsync();
        Assert.Null(Assert.Single(await store.LoadAsync()).Name);
    }

    private static async Task Until(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        while (!condition())
            await Task.Delay(5, timeout.Token);
    }

    private static List<string?> Texts(Window window) =>
        window.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text).ToList();

    private static List<string?> VisibleTexts(Window window) =>
        window.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text).ToList();

    private static void Capture(Window window, string name)
    {
        Dispatcher.UIThread.RunJobs();
        using var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        if (ScreenshotFolder is not null)
            frame.Save(Path.Combine(ScreenshotFolder, name + ".png"), PngBitmapEncoderOptions.Default);
    }
}
