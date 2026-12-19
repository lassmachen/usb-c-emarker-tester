using System;
using System.Collections.Generic;
using System.Globalization;
using LMUSBTest.Models;

namespace LMUSBTest.Services;

/// <summary>
/// Wandelt Zeilen des Testers in Nachrichten um. Reine Funktionen ohne Zustand;
/// fehlerhafte Eingaben ergeben <see cref="InvalidMessage"/>, nie eine Exception.
/// </summary>
public static class EMarkerParser
{
    private const string Prefix = "EM;";
    private const uint PdSvid = 0xFF00;
    private const uint CommandTypeAck = 1;
    private const uint CommandDiscoverIdentity = 1;

    /// <summary>Erkennt, ob eine Zeile vom Tester stammt (für die Port-Suche).</summary>
    public static bool IsTesterLine(string? line)
    {
        var text = line?.Trim();
        return text is not null && (text == "READY" || text.StartsWith(Prefix, StringComparison.Ordinal));
    }

    /// <summary>Kurzform: liefert das Kabel oder <c>null</c>, wenn die Zeile keines beschreibt.</summary>
    public static CableInfo? ParseCable(string? line) => (Parse(line) as CableMessage)?.Cable;

    public static TesterMessage Parse(string? line)
    {
        var text = line?.Trim() ?? "";
        if (text == "READY")
            return new ReadyMessage();
        if (!text.StartsWith(Prefix, StringComparison.Ordinal))
            return new InvalidMessage("Unbekannte Zeile");

        var payload = text[Prefix.Length..];
        if (payload == "NONE")
            return new NoMarkerMessage();

        var parts = payload.Split(';');
        var vdos = new uint[parts.Length];
        for (var i = 0; i < parts.Length; i++)
        {
            if (parts[i].Length != 8 ||
                !uint.TryParse(parts[i], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out vdos[i]))
                return new InvalidMessage($"VDO{i} ist kein 8-stelliger Hex-Wert");
        }

        var header = vdos[0];
        if (Bits(header, 31, 16) != PdSvid)
            return new InvalidMessage($"Unerwartete SVID 0x{Bits(header, 31, 16):X4}");
        if (Bits(header, 4, 0) != CommandDiscoverIdentity)
            return new InvalidMessage("Antwort gehört nicht zu Discover Identity");
        if (Bits(header, 7, 6) != CommandTypeAck)
            return new InvalidMessage("E-Marker hat die Abfrage nicht bestätigt (kein ACK)");

        return new CableMessage(Decode(vdos));
    }

    private static CableInfo Decode(uint[] vdos)
    {
        var reserved = new List<ReservedField>();

        // Meldet einen Rohwert als reserviert und gibt den Ersatzwert zurück.
        T Reserved<T>(string name, uint raw, T fallback)
        {
            reserved.Add(new ReservedField(name, raw));
            return fallback;
        }

        var version = Bits(vdos[0], 14, 13);
        var revision = version switch
        {
            0 => PdRevision.Pd20,
            1 => PdRevision.Pd3x,
            _ => Reserved("VDM-Version", version, PdRevision.Unknown)
        };
        var info = new CableInfo { Vdos = Array.AsReadOnly(vdos), PdRevision = revision };

        if (vdos.Length > 1)
        {
            var type = Bits(vdos[1], 29, 27);
            info = info with
            {
                VendorId = (ushort)Bits(vdos[1], 15, 0),
                CableType = type switch
                {
                    3 => CableType.Passive,
                    4 => CableType.Active,
                    _ => Reserved("Produkttyp", type, CableType.Unknown)
                }
            };
        }

        if (vdos.Length > 2)
            info = info with { CertificationId = vdos[2] };

        if (vdos.Length > 3)
        {
            info = info with
            {
                ProductId = (ushort)Bits(vdos[3], 31, 16),
                DeviceVersion = (ushort)Bits(vdos[3], 15, 0)
            };
        }

        if (vdos.Length > 4)
        {
            var vdo = vdos[4];
            var speed = Bits(vdo, 2, 0);
            var current = Bits(vdo, 6, 5);
            var latency = Bits(vdo, 16, 13);
            var plug = Bits(vdo, 19, 18);

            int? amps = current switch
            {
                1 => 3,
                2 => 5,
                _ => Reserved<int?>("Strom", current, null)
            };
            // Alle vier Werte des 2-Bit-Felds sind belegt: 20, 30, 40, 50 V.
            var volts = 20 + 10 * (int)Bits(vdo, 10, 9);
            // Bit 17 hat erst ab PD 3.x die Bedeutung "EPR-fähig".
            var epr = revision == PdRevision.Pd3x && Bits(vdo, 17, 17) == 1;

            info = info with
            {
                HasCableVdo = true,
                Speed = speed switch
                {
                    0 => UsbSpeed.Usb20,
                    1 => UsbSpeed.Usb32Gen1,
                    2 => UsbSpeed.Usb32Gen2,
                    3 => UsbSpeed.Usb4Gen3,
                    4 => UsbSpeed.Usb4Gen4,
                    _ => Reserved("Datenrate", speed, UsbSpeed.Unknown)
                },
                MaxCurrentAmps = amps,
                MaxVoltageVolts = volts,
                IsEprCapable = epr,
                Length = latency switch
                {
                    >= 1 and <= 7 => new CableLength(LengthKind.Meters, (int)latency),
                    8 => new CableLength(LengthKind.MoreThan7Meters),
                    9 => new CableLength(LengthKind.Optical),
                    _ => Reserved("Latenz/Länge", latency, default(CableLength))
                },
                PlugType = plug == 2 ? PlugType.UsbC : Reserved("Steckertyp", plug, PlugType.Unknown),
                MaxPowerWatts = CalculatePower(volts, amps, epr)
            };
        }

        return info with { ReservedFields = reserved.AsReadOnly() };
    }

    private static int? CalculatePower(int volts, int? amps, bool epr) => (volts, amps, epr) switch
    {
        (_, null, _) => null,
        // EPR-Kabel sind für 50 V ausgelegt, betrieben werden sie mit maximal 48 V.
        (50, 5, true) => 240,
        _ => volts * amps
    };

    /// <summary>Liest die Bits <paramref name="high"/>:<paramref name="low"/> (inklusive).</summary>
    private static uint Bits(uint value, int high, int low) =>
        (value >> low) & (uint)((1UL << (high - low + 1)) - 1);
}
