namespace LMUSBTest.Models;

/// <summary>Eine vom Tester empfangene, interpretierte Zeile.</summary>
public abstract record TesterMessage;

/// <summary>"READY": Der Tester ist gestartet.</summary>
public sealed record ReadyMessage : TesterMessage;

/// <summary>"EM;NONE": kein E-Marker erkannt.</summary>
public sealed record NoMarkerMessage : TesterMessage;

/// <summary>Gültige Discover-Identity-Antwort.</summary>
public sealed record CableMessage(CableInfo Cable) : TesterMessage;

/// <summary>Zeile, die sich nicht auswerten lässt (Fragment, Müll, NAK ...).</summary>
public sealed record InvalidMessage(string Reason) : TesterMessage;
