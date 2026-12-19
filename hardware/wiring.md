# Wiring (prototype)

Hardware in this folder is licensed under CERN-OHL-P-2.0 (see `LICENSE`).

## Parts

- WCH **CH32X035F8U6-EVT-R0** board
- USB-C female breakout with CC1 and CC2 broken out
- 5.1 kΩ resistor

## Board modification: remove R24

On the EVT board, the CC lines of the board's own USB-C port are connected to the
chip through two 0 Ω resistors. **R24** links the port to **PC14**, the pin used to talk
to the cable under test. Remove R24 so the host cable cannot disturb the measurement.

Check with a continuity tester before and after:

- before: R24 (one side) ↔ header pin PC14 beeps
- after: PC14 ↔ the USB-C port side of R24 must **not** beep

The board's own 5.1 kΩ pull-downs stay on the port side, so powering and flashing over
USB keep working.

## Connections

| Test socket (breakout) | → | EVT board |
|---|---|---|
| CC1 | → | PC14 |
| CC1 | → | 5.1 kΩ → GND |
| CC2 | → | VBUS pin next to the USB-C port (5 V) – this is VCONN |
| GND | → | GND |
| VBUS, D+, D-, SBU | | not connected |

Optional status LED: jumper **LED1 → PA0** on the EVT header.

**Note on VBUS pins:** the EVT board has more than one pin labelled VBUS. Use the one
that carries 5 V when the board is powered through its USB-C port (measure it). The VBUS
pin belonging to the USB-A port reads 0 V in that case.

## Power and data

Connect the EVT board's USB-C port to the PC with a **USB-A to USB-C** cable. This powers
the board and provides the USB CDC serial port. The ON/OFF switch must be ON.

## Expected voltages (no cable in the test socket)

| Point | Voltage |
|---|---|
| CC2 of the test socket | ~5 V |
| CC1 / PC14 | ~1.7–1.8 V |
