#pragma once
// ============================================================================
// USER HARDWARE CONFIGURATION - edit this file before compiling/uploading.
// Connect reads these capabilities and only shows the installed lighting types.
// RGB5V means a non-addressable RGB matrix driven through suitable circuitry;
// never connect a 5 V signal directly to an RP2040 GPIO.
// Single-color and RGB5V outputs share the external brightness/effect settings.
// ============================================================================
#define HAS_SINGLE_LED_ILLUMINATION 0
#define HAS_RGB5V 1
#define HAS_ADDRESSABLE_LEDS 1
// Active-low/common-anode RGB: 0% becomes HIGH (off), 100% becomes LOW.
#define RGB5V_ACTIVE_LOW 1
#define SINGLE_LED_ACTIVE_LOW 0
#define ADDRESSABLE_LED_COUNT 1
#define OCTOGLOW_MACRO_RGB_ORDER NEO_RGB
#define OCTOGLOW_MACRO_HAS_ENCODER 1
#define OCTOGLOW_MACRO_FIRMWARE_VERSION "0.2"
#define SERIAL_BAUD 115200

// GPIO assignments. Disabled outputs do not configure or drive their pins.
#ifdef PIN_LED
#undef PIN_LED
#endif
#define PIN_BUZZER 1
#define PIN_LED 28
#define PIN_RGB_LED 16
#define PIN_RGB5V_RED 11
#define PIN_RGB5V_GREEN 12
#define PIN_RGB5V_BLUE 2
#define PIN_B1 3
#define PIN_B2 4
#define PIN_B3 5
#define PIN_KNOB_BTN 15
#define PIN_ENC_A 27
#define PIN_ENC_B 26
#define PIN_B4 6
#define PIN_B5 7
#define PIN_B6 8
#define PIN_B7 14

#if HAS_SINGLE_LED_ILLUMINATION && HAS_RGB5V && (PIN_LED == PIN_RGB5V_RED || PIN_LED == PIN_RGB5V_GREEN || PIN_LED == PIN_RGB5V_BLUE)
#error Single-color and RGB5V outputs must use different GPIOs
#endif
#define HAS_EXTERNAL_LIGHTING (HAS_SINGLE_LED_ILLUMINATION || HAS_RGB5V)
#define DEFAULT_LIGHTING_MODE (HAS_ADDRESSABLE_LEDS ? (HAS_EXTERNAL_LIGHTING ? 0 : 1) : 2)
