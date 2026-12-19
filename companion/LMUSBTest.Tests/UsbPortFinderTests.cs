using LMUSBTest.Services.Usb;

namespace LMUSBTest.Tests;

public sealed class UsbPortFinderTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("lmusbtest").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Theory]
    [InlineData(0x1A86, 0xFE0C, "LM USB-C Tester", true)]
    [InlineData(0x1A86, 0xFE0C, " LM USB-C Tester\n", true)]
    [InlineData(0x1A86, 0xFE0C, "USB Serial", false)] // anderes WCH-Gerät
    [InlineData(0x1A86, 0xFE0C, null, false)]
    [InlineData(0x1A86, 0x7523, "LM USB-C Tester", false)]
    [InlineData(0x0403, 0xFE0C, "LM USB-C Tester", false)]
    public void Kennung(int vid, int pid, string? product, bool expected) =>
        Assert.Equal(expected, TesterUsbIdentity.Matches(vid, pid, product));

    [Theory]
    [InlineData("Serielles USB-Gerät (COM6)", "COM6")]
    [InlineData("USB Serial Device (COM12)", "COM12")]
    [InlineData("USB-Verbundgerät", null)]
    [InlineData(null, null)]
    public void Windows_Portname(string? name, string? expected)
    {
        if (OperatingSystem.IsWindows())
            Assert.Equal(expected, WindowsUsbPortFinder.ParsePortName(name));
    }

    [Fact]
    public void Linux_findet_nur_den_Tester()
    {
        // Aufbau wie in sysfs: USB-Gerät / Schnittstelle / tty / ttyACM0
        AddLinuxDevice("acm", "ttyACM0", "1a86", "fe0c", "LM USB-C Tester");
        AddLinuxDevice("wch", "ttyACM1", "1a86", "fe0c", "USB Serial");
        AddLinuxDevice("namenlos", "ttyACM2", "1a86", "fe0c", null);
        Assert.Equal(["/dev/ttyACM0"], FindLinux("acm"));
        Assert.Empty(FindLinux("wch"));
        Assert.Empty(FindLinux("namenlos"));

        Directory.CreateDirectory(Path.Combine(_folder, "seriell", "tty", "ttyS0"));
        Assert.Empty(FindLinux("seriell"));
    }

    private IReadOnlyList<string> FindLinux(string device)
    {
        var tty = Directory.GetDirectories(Path.Combine(_folder, device), "tty", SearchOption.AllDirectories).Single();
        return new LinuxUsbPortFinder(tty).FindTesterPorts();
    }

    private void AddLinuxDevice(string device, string tty, string vid, string pid, string? product)
    {
        var folder = Path.Combine(_folder, device);
        Directory.CreateDirectory(Path.Combine(folder, "interface", "tty", tty));
        File.WriteAllText(Path.Combine(folder, "idVendor"), vid + "\n");
        File.WriteAllText(Path.Combine(folder, "idProduct"), pid + "\n");
        if (product is not null)
            File.WriteAllText(Path.Combine(folder, "product"), product + "\n");
    }

    [Fact]
    public void Mac_findet_Tester_auch_hinter_Hub()
    {
        var tester = MacDevice("LM USB-C Tester", "/dev/cu.usbmodem1101");
        var other = MacDevice("USB Serial", "/dev/cu.usbmodem2201");
        var hub = $"<dict><key>idVendor</key><integer>1507</integer><key>IORegistryEntryChildren</key><array>{tester}{other}</array></dict>";
        Assert.Equal(["/dev/cu.usbmodem1101"], MacUsbPortFinder.ParsePorts(Plist(hub + tester + other)));
        Assert.Empty(MacUsbPortFinder.ParsePorts(Plist(other)));
        Assert.Empty(MacUsbPortFinder.ParsePorts(""));
    }

    private static string Plist(string content) =>
        "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n" +
        "<!DOCTYPE plist PUBLIC \"-//Apple//DTD PLIST 1.0//EN\" \"http://www.apple.com/DTDs/PropertyList-1.0.dtd\">\n" +
        $"<plist version=\"1.0\"><array>{content}</array></plist>";

    private static string MacDevice(string product, string port) =>
        $"""
         <dict>
           <key>idProduct</key><integer>65036</integer>
           <key>idVendor</key><integer>6790</integer>
           <key>USB Product Name</key><string>{product}</string>
           <key>IORegistryEntryChildren</key><array><dict>
             <key>IORegistryEntryChildren</key><array><dict>
               <key>IOCalloutDevice</key><string>{port}</string>
             </dict></array>
           </dict></array>
         </dict>
         """;
}
