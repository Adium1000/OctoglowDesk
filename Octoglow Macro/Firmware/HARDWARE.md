# Hardware configuration

Edit `HardwareConfig.h` before compiling. Keep it beside the `.ino` file.

- `HAS_SINGLE_LED_ILLUMINATION`: single-color external lighting.
- `HAS_RGB5V`: non-addressable RGB matrix with separate R/G/B pins.
- `HAS_ADDRESSABLE_LEDS`: addressable pixels; set count and RGB order.
- `RGB5V_ACTIVE_LOW`: 1 for the current common-anode/inverted driver; 0 for active-high drivers.
- `SINGLE_LED_ACTIVE_LOW`: polarity of single-color lighting.

Connect reads `LIGHTCAPS` and hides outputs not installed. External single-color/RGB lighting shares brightness and effect; addressable lighting has separate brightness/effect. RGB outputs use the selected tab color. Off drives active-low RGB channels HIGH. Use suitable 5 V LED drivers; RP2040 GPIO is 3.3 V.

Firmware version numbers are intentionally unchanged. Compile/upload after changing hardware flags. GPIOs must not overlap inputs, buzzer or OLED wiring. Cloud GPIO28/29 share a PWM slice: its single-color output uses an independent timer, preserving buzzer pitch.


## Independent RGB colors (2026-11-06)

Addressable TABRGB/COLOR remains unchanged. RGB5V now uses EXTRGB/EXTCOLOR,
with a separate RGB triplet for each tab. EEPROM version 10 initializes each
new external color from the previous shared color, preserving the appearance
on upgrade. Both palettes follow tab creation, deletion, reordering, factory
reset and backup/restore. Connect shows two color pickers when both outputs
are enabled. Hardware pins and active-low polarity remain in HardwareConfig.h.
The advertised firmware version remains 0.2 as requested.
