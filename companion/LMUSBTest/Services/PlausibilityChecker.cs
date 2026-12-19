using System.Collections.Generic;
using System.Linq;
using LMUSBTest.Models;

namespace LMUSBTest.Services;

/// <summary>Erzeugt neutrale Hinweise zu auffälligen Angaben. Bewusst kein Urteil über das Kabel.</summary>
public static class PlausibilityChecker
{
    public static IReadOnlyList<string> Check(CableInfo cable)
    {
        var hints = new List<string>();

        if (cable.CertificationId == 0)
            hints.Add("Keine USB-IF-Zertifizierungs-ID hinterlegt. Das ist häufig und sagt allein nichts über die Qualität aus.");

        if (cable.VendorId == 0)
            hints.Add("Hersteller-VID ist 0, der Hersteller lässt sich daraus nicht ablesen.");

        if (!cable.HasCableVdo)
            hints.Add("Die Antwort ist unvollständig. Es fehlen Angaben zu Leistung, Datenrate oder Länge.");

        if (cable.ReservedFields.Count > 0)
        {
            var fields = string.Join(", ", cable.ReservedFields.Select(f => $"{f.Name} ({f.RawValue})"));
            hints.Add($"Unbekannte oder reservierte Werte: {fields}.");
        }

        if (cable.IsEprCapable && cable.MaxVoltageVolts != 50)
            hints.Add($"EPR-Bit gesetzt, als Spannung sind aber {cable.MaxVoltageVolts} V statt 50 V angegeben.");

        if (cable.PdRevision == PdRevision.Pd3x && cable is { MaxVoltageVolts: 50, IsEprCapable: false })
            hints.Add("50 V angegeben, aber EPR-Bit nicht gesetzt. Netzteile geben dann möglicherweise nur bis 20 V aus.");

        if (cable.PdRevision == PdRevision.Pd20 && cable.MaxVoltageVolts > 20)
            hints.Add($"{cable.MaxVoltageVolts} V bei einer PD-2.0-Antwort ist ungewöhnlich. Spannung und Leistung sind hier evtl. nicht aussagekräftig.");

        return hints;
    }
}
