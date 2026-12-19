using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using LMUSBTest.ViewModels;

namespace LMUSBTest.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }

    /// <summary>Speichern-Dialog für den CSV-Export. Liefert <c>false</c> bei Abbruch.</summary>
    public async Task<bool> SaveTextFileAsync(string suggestedName, string content)
    {
        using var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Verlauf exportieren",
            SuggestedFileName = suggestedName,
            DefaultExtension = "csv",
            FileTypeChoices = [new FilePickerFileType("CSV-Datei") { Patterns = ["*.csv"] }]
        });
        if (file is null)
            return false;

        await using var stream = await file.OpenWriteAsync();
        // Mit BOM, sonst zeigt Excel Umlaute falsch an.
        await using var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        await writer.WriteAsync(content);
        return true;
    }

    private async void OnPortListOpened(object? sender, EventArgs e)
    {
        if (DataContext is MainViewModel viewModel)
            await viewModel.RefreshPortsAsync();
    }
}
