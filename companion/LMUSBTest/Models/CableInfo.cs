using System.Collections.Generic;

namespace LMUSBTest.Models;

/// <summary>PD-Generation laut VDM-Version im Header.</summary>
public enum PdRevision { Unknown, Pd20, Pd3x }

public enum CableType { Unknown, Passive, Active }

public enum UsbSpeed { Unknown, Usb20, Usb32Gen1, Usb32Gen2, Usb4Gen3, Usb4Gen4 }

public enum PlugType { Unknown, UsbC }

/// <summary>Längenklasse, abgeleitet aus der Latenz. Bei <see cref="Meters"/> steht der Wert in <see cref="CableLength.Meters"/>.</summary>
public enum LengthKind { Unknown, Meters, MoreThan7Meters, Optical }

public readonly record struct CableLength(LengthKind Kind, int Meters = 0);

/// <summary>Ein Feld, dessen Rohwert laut Tabelle reserviert oder unbekannt ist.</summary>
public sealed record ReservedField(string Name, uint RawValue);

/// <summary>
/// Dekodierte Discover-Identity-Antwort eines Kabels.
/// <c>null</c> bedeutet: VDO nicht gesendet oder Wert reserviert.
/// </summary>
public sealed record CableInfo
{
    public required IReadOnlyList<uint> Vdos { get; init; }
    public PdRevision PdRevision { get; init; }

    // VDO1: ID-Header
    public ushort? VendorId { get; init; }
    public CableType CableType { get; init; }

    // VDO2: Cert Stat
    public uint? CertificationId { get; init; }

    // VDO3: Product VDO
    public ushort? ProductId { get; init; }
    public ushort? DeviceVersion { get; init; }

    // VDO4: Cable VDO
    public bool HasCableVdo { get; init; }
    public UsbSpeed Speed { get; init; }
    public int? MaxCurrentAmps { get; init; }
    public int? MaxVoltageVolts { get; init; }
    public bool IsEprCapable { get; init; }
    public CableLength Length { get; init; }
    public PlugType PlugType { get; init; }

    public int? MaxPowerWatts { get; init; }

    public IReadOnlyList<ReservedField> ReservedFields { get; init; } = [];

    /// <summary><c>true</c>, wenn eine Zertifizierungs-ID hinterlegt ist.</summary>
    public bool IsCertified => CertificationId is > 0;
}
