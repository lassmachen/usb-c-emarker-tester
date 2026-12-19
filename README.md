# USB-C E-Marker Tester

**Find out what your USB-C cable can really do.** An open-source tester that reads the
e-marker chip inside USB-C cables and shows rated power (60 / 100 / 240 W), current
(3 A / 5 A), data speed (USB 2.0 up to USB4), length and manufacturer – and helps spot
cables whose label doesn't match what the chip reports.

Built on the **WCH CH32X035**, a ~0.30 € RISC-V microcontroller with a built-in
USB Power Delivery PHY. No FUSB302 or other PD controller needed.

> Status: working prototype. The firmware reads e-markers reliably, and the
> [companion app](companion/) (C# / Avalonia, Windows · macOS · Linux) decodes them.

<p align="center">
  <img src="hardware/images/IMG_0240.JPG" width="45%" alt="CH32X035 EVT board wired to the test socket">
  <img src="hardware/images/IMG_0241.JPG" width="45%" alt="USB-C test socket breakout with 5.1 kΩ resistor on CC1">
</p>
<p align="center"><em>Prototype: CH32X035 EVT board (left) and the USB-C test socket with 5.1 kΩ on CC1 (right)</em></p>

## How it works

Every USB-C cable rated for more than 3 A (60 W) or faster than USB 2.0 must contain a
small chip in its plug, the **e-marker**. When powered through the VCONN pin, it answers a
USB PD *Discover Identity* request sent on **SOP'**. The tester:

1. powers the cable plug's e-marker with 5 V on CC2 (VCONN),
2. sends *Discover Identity* on CC1 via the CH32X035's PD PHY,
3. prints the raw answer over USB CDC, e.g.
   `EM;FF008041;1C0005AC;00000A26;17810100;A1084050`,
4. the companion app decodes it into something human-readable.

<p align="center">
  <img src="hardware/images/IMG_0242.png" alt="Serial output: EM;NONE, then the raw answer of a 100 W cable">
</p>

## Example results

| Cable | Power | Data | Length | Vendor ID | USB-IF cert. |
|---|---|---|---|---|---|
| Apple USB-C charge cable, 2 m | 100 W (5 A) | USB 2.0 | ~2 m | 0x05AC (Apple) | yes |
| Ugreen braided 100 W | 100 W (5 A) | USB 2.0 | ~2 m | none (0x0000) | no |
| Essager 100 W | 100 W (5 A) | USB 3.2 Gen 2 (claimed) | ~1 m | none (0x0000) | no |

Many brand-name cables use generic e-marker chips without a vendor ID, so a missing
VID alone does not mean a cable is fake.

## Hardware (prototype)

| Part | Notes | approx. price |
|---|---|---|
| CH32X035F8U6-EVT-R0 board (WCH) | official dev board with download button | ~9 € |
| USB-C female breakout | CC1 and CC2 broken out (e.g. 16-pin "USB 3.1" breakout) | ~1 € |
| 5.1 kΩ resistor | CC1 to GND | – |

One small modification is needed on the EVT board: remove **R24** (0 Ω), which connects
the board's own USB-C port to PC14. See [hardware/wiring.md](hardware/wiring.md).

## Getting started

1. Build the hardware: [hardware/wiring.md](hardware/wiring.md)
2. Set up Arduino IDE and flash the firmware: [docs/setup-arduino.md](docs/setup-arduino.md)
3. Start the [companion app](companion/) – or open any serial monitor at 115200 baud –
   and plug in a cable
4. Decoding reference: [docs/emarker-format.md](docs/emarker-format.md)

## Limitations

- The tester reports **what the e-marker claims**. It does not measure real data
  throughput or the actual resistance of the wires.
- Cables without an e-marker (most 60 W USB 2.0 charge cables) show `EM;NONE` – that is
  normal and compliant.
- CC2 is hard-wired to VCONN, so some cables only answer in one plug orientation.
  If nothing is found, flip the plug.

## Roadmap

- [x] Read e-markers with the CH32X035 PD PHY
- [x] USB CDC output, no extra USB-serial chip
- [x] Cross-platform companion app (C# / Avalonia)
- [ ] Own USB PID from pid.codes
- [ ] Carrier PCB and 3D-printed enclosure
- [ ] Charger analysis (source capabilities, PPS), PD trigger
- [ ] Power and cable-resistance measurement (INA226)

## Repository layout

```
firmware/    CH32X035 Arduino sketch
companion/   desktop app (C# / Avalonia)
hardware/    wiring, photos, later PCB files
docs/        setup and protocol notes
```

## License

- Software (firmware, companion): [MIT](LICENSE)
- Hardware (wiring, PCB designs in `hardware/`): [CERN-OHL-P-2.0](hardware/LICENSE)

Made by [LASSMACHEN Solutions](https://lassmachen.org) · featured on Hugos Techlab.
