using LMUSBTest.Services;

namespace LMUSBTest.Tests;

public class PlausibilityCheckerTests
{
    private static IReadOnlyList<string> Check(string line) => PlausibilityChecker.Check(EMarkerParser.ParseCable(line)!);

    [Fact]
    public void Apple_hat_keine_Hinweise() => Assert.Empty(Check(EMarkerParserTests.Apple));

    [Fact]
    public void Ugreen_ohne_Zertifikat_und_VID()
    {
        var hints = Check(EMarkerParserTests.Ugreen);
        Assert.Equal(2, hints.Count);
        Assert.Contains("Zertifizierungs-ID", hints[0]);
        Assert.Contains("VID ist 0", hints[1]);
    }

    [Theory]
    [InlineData("EM;FF00A041;1C0005AC;00000001;00000000;000A2040", "EPR-Bit gesetzt")]
    [InlineData("EM;FF00A041;1C0005AC;00000001;00000000;00082640", "EPR-Bit nicht gesetzt")]
    [InlineData("EM;FF008041;1C0005AC;00000001;00000000;00082640", "PD-2.0-Antwort")]
    [InlineData("EM;FF00A041;1C0005AC;00000001;00000000;00082045", "Datenrate (5)")]
    [InlineData("EM;FF00A041;1C0005AC;00000001", "unvollständig")]
    public void Einzelner_Hinweis(string line, string expected) => Assert.Contains(expected, Assert.Single(Check(line)));

    [Fact]
    public void Vollwertiges_EPR_Kabel_hat_keine_Hinweise() =>
        Assert.Empty(Check("EM;FF00A041;1C0005AC;00000001;00000000;000A2644"));
}
