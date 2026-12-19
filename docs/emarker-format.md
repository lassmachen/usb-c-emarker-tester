# E-marker answer format

The firmware prints the data objects (VDOs) of the cable's *Discover Identity* ACK:

```
EM;<VDO0>;<VDO1>;<VDO2>;<VDO3>;<VDO4>
```

All values are 32-bit, hex, little-endian as received.

## VDO0 – VDM header

| Bits | Meaning |
|---|---|
| 31:16 | SVID, must be `0xFF00` (PD SID) |
| 15 | structured VDM (1) |
| 14:13 | VDM version |
| 7:6 | command type: 1 = ACK, 2 = NAK, 3 = BUSY |
| 4:0 | command: 1 = Discover Identity |

`0xFF00A041` = answer of a PD 3.x e-marker, `0xFF008041` = PD 2.0 e-marker.

## VDO1 – ID header

| Bits | Meaning |
|---|---|
| 29:27 | product type: 3 = passive cable, 4 = active cable |
| 15:0 | USB vendor ID (0 = not set) |

## VDO2 – Cert Stat

USB-IF certification ID (XID). 0 = none.

## VDO3 – Product VDO

| Bits | Meaning |
|---|---|
| 31:16 | product ID |
| 15:0 | bcdDevice |

## VDO4 – Cable VDO (passive cable)

| Bits | Meaning |
|---|---|
| 19:18 | plug type: 2 = USB-C |
| 17 | EPR capable (PD 3.x) |
| 16:13 | latency: 1 = <10 ns (~1 m), 2 = ~2 m, 3 = ~3 m … 8 = >7 m, 9 = optical |
| 10:9 | max. VBUS voltage: 0 = 20 V, 1 = 30 V, 2 = 40 V, 3 = 50 V (EPR) |
| 6:5 | max. VBUS current: 1 = 3 A, 2 = 5 A |
| 2:0 | USB speed: 0 = USB 2.0, 1 = USB 3.2 Gen 1, 2 = USB 3.2 Gen 2 / USB4 Gen 2, 3 = USB4 Gen 3, 4 = USB4 Gen 4 |

Rated power: 20 V × 3 A = 60 W, 20 V × 5 A = 100 W, 50 V + EPR × 5 A = 240 W
(48 V operation).

## Examples

| Raw line | Decoded |
|---|---|
| `EM;FF008041;1C0005AC;00000A26;17810100;A1084050` | Apple (0x05AC), PID 0x1781, certified, passive, USB 2.0, 5 A, 100 W, ~2 m |
| `EM;FF00A041;18000000;00000000;00000000;00084040` | no VID, not certified, passive, USB 2.0, 5 A, 100 W, ~2 m |
| `EM;FF00A041;18000000;00000000;00000000;00082042` | no VID, not certified, passive, USB 3.2 Gen 2, 5 A, 100 W, ~1 m |
