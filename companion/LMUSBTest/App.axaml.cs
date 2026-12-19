using System;
using System.Diagnostics;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using LMUSBTest.Services;
using LMUSBTest.Services.Usb;
using LMUSBTest.ViewModels;
using LMUSBTest.Views;

namespace LMUSBTest;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var window = new MainWindow();
            var vendors = new VendorDatabase();
            var history = new HistoryViewModel(new HistoryStore(AppPaths.HistoryFile), vendors, window.SaveTextFileAsync);
            var viewModel = new MainViewModel(
                new SerialService(new SerialPortProvider(), UsbPortFinder.CreateForCurrentPlatform()),
                vendors, history, AppPaths.UsbIdsCandidates,
                action => Dispatcher.UIThread.Post(action));

            window.DataContext = viewModel;
            window.Opened += async (_, _) => await viewModel.StartAsync();
            desktop.Exit += (_, _) => Shutdown(viewModel);
            desktop.MainWindow = window;
        }

        base.OnFrameworkInitializationCompleted();
    }

    private static void Shutdown(MainViewModel viewModel)
    {
        try
        {
            // Außerhalb des UI-Threads, damit das Warten hier nicht blockiert. Die Grenze greift,
            // falls ein Treiber beim Schließen hängt.
            Task.Run(() => viewModel.DisposeAsync().AsTask()).Wait(TimeSpan.FromSeconds(3));
        }
        catch (AggregateException e)
        {
            Trace.TraceError($"Fehler beim Beenden: {e.InnerException}");
        }
    }
}
