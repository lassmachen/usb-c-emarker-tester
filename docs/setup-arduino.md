# Arduino IDE setup and flashing

## 1. Install the WCH core

1. Arduino IDE → *File → Preferences → Additional boards manager URLs*:
   `https://github.com/openwch/board_manager_files/raw/main/package_ch32v_index.json`
2. Boards manager → install **CH32 MCU EVT Boards**.
3. Select board **CH32X035 EVT**.

### USB CDC support

USB CDC for the CH32X035 is newer than release 1.0.7 of the core. Until a newer release
is published, copy the current `main` branch of
[openwch/arduino_core_ch32](https://github.com/openwch/arduino_core_ch32) over the
installed core:

1. Close the Arduino IDE and back up
   `%LOCALAPPDATA%\Arduino15\packages\WCH\hardware\ch32v\1.0.7\`.
2. Download the repository as ZIP, extract it and copy its contents into that folder,
   overwriting existing files.
3. Start the IDE. Under *Tools* select **USB support → USB CDC Serial**.

If the menu does not appear, close the IDE and delete `%APPDATA%\arduino-ide` and
`%LOCALAPPDATA%\Temp\arduino` (IDE cache), then start it again.

## 2. Optional: custom USB names

The USB strings live in the core, in `cores/arduino/usbfs_x035/usb_desc.c`
(arrays `MyManuInfo`, `MyProdInfo`, `MySerNumInfo`). The first byte of each array is
`2 + 2 × number of characters`, the second is `0x03`, then every character followed by
`0`. Example used by this project:

```c
const uint8_t  MyProdInfo[] =
{
    0x20, 0x03, 'L',0, 'M',0, ' ',0, 'U',0, 'S',0, 'B',0, '-',0, 'C',0,
                ' ',0, 'T',0, 'e',0, 's',0, 't',0, 'e',0, 'r',0
};
```

The VID/PID are set in `usb_desc.h` (`USB_VID`, `USB_PID`).

After editing core files, delete `%LOCALAPPDATA%\Temp\arduino` so the core is rebuilt,
and uninstall the old device in Windows Device Manager before plugging the board in again.

## 3. Flash with WCHISPTool

1. Open `firmware/emarker_reader/emarker_reader.ino`.
2. *Sketch → Export compiled binary*.
3. Install **WCHISPTool** from [wch-ic.com](https://www.wch-ic.com/downloads/WCHISPTool_Setup_exe.html).
4. Hold the **Download** button on the EVT board while plugging in the USB cable.
5. In WCHISPTool: chip series **CH32X03x**, model **CH32X035F8U**, port **USB**,
   click *Search* and select the device.
6. Load the exported `.hex` as *Object File1*.
7. **Untick "Enable RRP"** (read protection). The tool tends to tick it again on start.
8. Click *Download*, then unplug and replug the board.

### "Read-Protect is enabled"

If the board was flashed with RRP enabled, click **Deprotect** (this erases the flash),
replug in download mode, untick *Enable RRP* and download again.
