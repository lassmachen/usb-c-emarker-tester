# LM USB-C Tester – Companion app

Cross-platform desktop app (C# / .NET 10, Avalonia) for the e-marker tester.

## Features

- Finds the tester automatically (USB VID/PID and product name, fallback: listens on all
  serial ports for `READY` / `EM;` lines) and reconnects when it is unplugged
- Decodes the e-marker answer: power, current, voltage, data speed, length, cable type,
  vendor, product ID and USB-IF certification
- Vendor names from a built-in table, extended by a `usb.ids` file if one is found
- Plausibility hints, e.g. missing certification, vendor ID 0 or reserved values
- History of tested cables with optional names, CSV export

Runs on Windows, macOS and Linux.

## Download

Ready-to-run builds for Windows, macOS and Linux are on the
[Releases page](https://github.com/lassmachen/usb-c-emarker-tester/releases) – no .NET
installation needed.

## Build and run

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```
cd companion
dotnet run --project LMUSBTest
```

Run the tests:

```
dotnet test
```

## Data

History is stored as `history.json` in:

- Windows: `%APPDATA%\LMUSBTest`
- macOS: `~/Library/Application Support/LMUSBTest`
- Linux: `~/.config/LMUSBTest`

For full vendor names, place a copy of [usb.ids](http://www.linux-usb.org/usb.ids) in that
folder (on Linux the system copy is used automatically).

## Structure

```
LMUSBTest/
  Models/       CableInfo, history entries, tester messages
  Services/     EMarkerParser, SerialService, USB port finders, vendor database, CSV export
  ViewModels/   MVVM (CommunityToolkit.Mvvm)
  Views/        Avalonia UI
LMUSBTest.Tests/  xUnit tests (parser, plausibility checks, serial handling, UI)
```

The protocol and bit layout are documented in [../docs/emarker-format.md](../docs/emarker-format.md).
