# SPE Expert serial protocol (notes)

This project implements behavior documented in **SPE’s Application Programmer’s Guide**. Do **not** redistribute the vendor PDF here; obtain it from SPE:

- [SPE Application Programmer’s Guide (PDF)](https://www.spetlc.com/images/download/SPE_Application_Programmers_Guide.pdf)

## Transport

- Typical **RS-232** settings: **8-N-1**. Default baud in this plugin is **9600** (per SPE documentation). Some community integrations use **115200**; if your link does not respond, try matching the baud rate used by your USB/serial adapter and firmware.

## Binary commands (development reference)

The following **six-byte** patterns are used in the wild (e.g. OH2GEK’s remote server) and are embedded in `SpeProtocol` for polling and toggles:

| Pattern (hex) | Role |
|---------------|------|
| `55 55 55 01 90 90` | Status poll |
| `55 55 55 01 0D 0D` | Operate / standby toggle |
| `55 55 55 01 04 04` | Antenna toggle |
| `55 55 55 01 01 01` | Input toggle |
| `55 55 55 01 09 09` | Tune |
| `55 55 55 01 0B 0B` | Gain toggle |

**Checksum / framing:** the authoritative definition is in the SPE PDF. This implementation sends the frames as-is; extend `SpeProtocol` if your firmware revision requires different CRC or length rules.

## Status line (CSV)

After a poll, the amplifier may return a **comma-separated** line terminated by **CRLF** (`\r\n`). The parser in `SpeCsvStatusParser` maps at least **20** fields; indices used include:

| Index | Meaning (typical) |
|-------|-------------------|
| 2 | `O` operate / `S` standby |
| 3 | `R` receive / `T` transmit |
| 6 | Band code (two digits) |
| 10 | Forward power |
| 11–12 | SWR-related values |
| 13–15 | Voltage, drain, PA temperature |
| 18–19 | Warning / error codes (`N` = none) |

Validate against your hardware and the official PDF for your model.
