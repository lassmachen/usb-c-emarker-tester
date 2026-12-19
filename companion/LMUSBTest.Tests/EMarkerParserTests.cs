using LMUSBTest.Models;
using LMUSBTest.Services;

namespace LMUSBTest.Tests;

public class EMarkerParserTests
{
    public const string Apple = "EM;FF008041;1C0005AC;00000A26;17810100;A1084050";
    public const string Ugreen = "EM;FF00A041;18000000;00000000;00000000;00084040";
    public const string Essager = "EM;FF00A041;18000000;00000000;00000000;00082042";

    /// <summary>PD-3.x-Antwort mit frei wählbarem Cable VDO.</summary>
    private static CableInfo WithCableVdo(uint vdo, string header = "FF00A041") =>
        EMarkerParser.ParseCable($"EM;{header};18000000;00000000;00000000;{vdo:X8}")!;

    private static uint Vdo(uint speed = 0, uint current = 2, uint voltage = 0, uint latency = 1, uint epr = 0, uint plug = 2) =>
        speed | current << 5 | voltage << 9 | latency << 13 | epr << 17 | plug << 18;

    // ---- Echte Kabel ----

    [Fact]
    public void Apple_2m()
    {
        var c = EMarkerParser.ParseCable(Apple)!;
        Assert.Equal(PdRevision.Pd20, c.PdRevision);
        Assert.Equal((ushort)0x05AC, c.VendorId);
        Assert.Equal((ushort)0x1781, c.ProductId);
        Assert.Equal((ushort)0x0100, c.DeviceVersion);
        Assert.Equal(0xA26u, c.CertificationId);
        Assert.True(c.IsCertified);
        AssertCable(c, UsbSpeed.Usb20, 2);
    }

    [Fact]
    public void Ugreen_2m()
    {
        var c = EMarkerParser.ParseCable(Ugreen)!;
        AssertNoVendor(c);
        AssertCable(c, UsbSpeed.Usb20, 2);
    }

    [Fact]
    public void Essager_1m()
    {
        var c = EMarkerParser.ParseCable(Essager)!;
        AssertNoVendor(c);
        AssertCable(c, UsbSpeed.Usb32Gen2, 1);
    }

    private static void AssertNoVendor(CableInfo c)
    {
        Assert.Equal(PdRevision.Pd3x, c.PdRevision);
        Assert.Equal((ushort)0, c.VendorId);
        Assert.Equal(0u, c.CertificationId);
        Assert.False(c.IsCertified);
    }

    private static void AssertCable(CableInfo c, UsbSpeed speed, int meters)
    {
        Assert.Equal(CableType.Passive, c.CableType);
        Assert.Equal(speed, c.Speed);
        Assert.Equal(5, c.MaxCurrentAmps);
        Assert.Equal(20, c.MaxVoltageVolts);
        Assert.Equal(100, c.MaxPowerWatts);
        Assert.Equal(new CableLength(LengthKind.Meters, meters), c.Length);
        Assert.Equal(PlugType.UsbC, c.PlugType);
        Assert.False(c.IsEprCapable);
        Assert.Empty(c.ReservedFields);
        Assert.Equal(5, c.Vdos.Count);
    }

    // ---- Zeilenarten ----

    [Theory]
    [InlineData("READY")]
    [InlineData("READY\r\n")]
    public void Ready(string line) => Assert.IsType<ReadyMessage>(EMarkerParser.Parse(line));

    [Fact]
    public void None() => Assert.IsType<NoMarkerMessage>(EMarkerParser.Parse("EM;NONE\r"));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Hallo")]
    [InlineData("EM")]
    [InlineData("EM;")]
    [InlineData("EM;;;")]
    [InlineData("EM;FF00A04")]
    [InlineData("EM;FF00A0411")]
    [InlineData("EM;XYZXYZXY")]
    [InlineData("EM;FF00A041;1800 000")]
    [InlineData("EM;FF00A041;-1800000")]
    [InlineData("EM;FF00A041;18000000;")]
    [InlineData("EM;12340041;18000000")] // falsche SVID
    [InlineData("EM;FF00A001;18000000")] // Anfrage statt ACK
    [InlineData("EM;FF00A081")]          // NAK
    [InlineData("EM;FF00A042;18000000")] // anderes Kommando
    [InlineData("0A041;18000000;00000000")] // mitten in der Zeile eingestiegen
    public void Ungueltige_Zeilen_ergeben_InvalidMessage(string? line)
    {
        Assert.IsType<InvalidMessage>(EMarkerParser.Parse(line));
        Assert.Null(EMarkerParser.ParseCable(line));
    }

    [Theory]
    [InlineData("READY\r", true)]
    [InlineData("EM;NONE", true)]
    [InlineData(Apple, true)]
    [InlineData("READYX", false)]
    [InlineData("$GPGGA,123", false)]
    [InlineData(null, false)]
    public void IsTesterLine(string? line, bool expected) => Assert.Equal(expected, EMarkerParser.IsTesterLine(line));

    // ---- Einzelne Felder ----

    [Theory]
    [InlineData(0, UsbSpeed.Usb20)]
    [InlineData(1, UsbSpeed.Usb32Gen1)]
    [InlineData(2, UsbSpeed.Usb32Gen2)]
    [InlineData(3, UsbSpeed.Usb4Gen3)]
    [InlineData(4, UsbSpeed.Usb4Gen4)]
    [InlineData(5, UsbSpeed.Unknown)]
    [InlineData(7, UsbSpeed.Unknown)]
    public void Datenrate(uint raw, UsbSpeed expected) => Assert.Equal(expected, WithCableVdo(Vdo(speed: raw)).Speed);

    [Theory]
    [InlineData(0, 2, 0, 100)]
    [InlineData(0, 1, 0, 60)]
    [InlineData(1, 2, 0, 150)]
    [InlineData(2, 1, 0, 120)]
    [InlineData(3, 2, 1, 240)]
    [InlineData(3, 1, 1, 150)]
    [InlineData(3, 2, 0, 250)]
    [InlineData(0, 0, 0, null)]
    [InlineData(3, 3, 1, null)]
    public void Leistung(uint voltage, uint current, uint epr, int? watts) =>
        Assert.Equal(watts, WithCableVdo(Vdo(voltage: voltage, current: current, epr: epr)).MaxPowerWatts);

    [Theory]
    [InlineData(0, LengthKind.Unknown, 0)]
    [InlineData(1, LengthKind.Meters, 1)]
    [InlineData(3, LengthKind.Meters, 3)]
    [InlineData(7, LengthKind.Meters, 7)]
    [InlineData(8, LengthKind.MoreThan7Meters, 0)]
    [InlineData(9, LengthKind.Optical, 0)]
    [InlineData(10, LengthKind.Unknown, 0)]
    [InlineData(15, LengthKind.Unknown, 0)]
    public void Laenge(uint raw, LengthKind kind, int meters) =>
        Assert.Equal(new CableLength(kind, meters), WithCableVdo(Vdo(latency: raw)).Length);

    [Fact]
    public void Epr_Bit_gilt_nur_bei_PD3()
    {
        var vdo = Vdo(voltage: 3, epr: 1);
        Assert.True(WithCableVdo(vdo).IsEprCapable);
        Assert.False(WithCableVdo(vdo, "FF008041").IsEprCapable);
    }

    [Theory]
    [InlineData("18000000", CableType.Passive)]
    [InlineData("20000000", CableType.Active)]
    [InlineData("00000000", CableType.Unknown)]
    [InlineData("30000000", CableType.Unknown)]
    public void Kabeltyp(string idHeader, CableType expected) =>
        Assert.Equal(expected, EMarkerParser.ParseCable($"EM;FF00A041;{idHeader}")!.CableType);

    [Fact]
    public void Reservierte_Werte_werden_gemeldet()
    {
        var c = WithCableVdo(0xFFFFFFFF, "FF00E041");
        Assert.Equal(PdRevision.Unknown, c.PdRevision);
        Assert.Equal(PlugType.Unknown, c.PlugType);
        Assert.Equal(
            ["VDM-Version", "Strom", "Datenrate", "Latenz/Länge", "Steckertyp"],
            c.ReservedFields.Select(f => f.Name));
    }

    [Fact]
    public void Fehlende_VDOs_bleiben_leer()
    {
        var c = EMarkerParser.ParseCable("EM;FF00A041")!;
        Assert.Null(c.VendorId);
        Assert.Null(c.CertificationId);
        Assert.Null(c.ProductId);
        Assert.Null(c.MaxPowerWatts);
        Assert.False(c.HasCableVdo);
        Assert.False(c.IsCertified);
    }

    [Fact]
    public void Zufallswerte_stuerzen_nie_ab()
    {
        var random = new Random(42);
        for (var i = 0; i < 20_000; i++)
        {
            var body = Enumerable.Range(0, random.Next(0, 8)).Select(_ => $";{(uint)random.NextInt64(0x1_0000_0000):X8}");
            var cable = EMarkerParser.ParseCable("EM;FF00A041" + string.Concat(body));
            Assert.NotNull(cable);
            PlausibilityChecker.Check(cable);
        }
    }
}
