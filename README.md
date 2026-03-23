# SPEExpert

PgTgBridge plugin for **SPE Expert** amplifiers using the vendor **RS-232 / USB serial** protocol (binary command frames and comma-separated status lines).

## Requirements

- Windows with [PgTgBridge](https://www.pg-radiosport.com/) installed (`PgTg.dll` references under `C:\Program Files\PgTgBridge\bin\`).
- Physical or virtual serial pair (e.g. **com0com**) for development testing.

## Build

```text
dotnet build SPEExpert.slnx
```

## Deploy plugin

See **`Docs/INSTALLATION_GUIDE.md`** for prerequisites, build output paths, **`scripts/Deploy-ToPgTgBridge.ps1`**, Plugin Manager serial setup, and troubleshooting.

Copy `SPEExpert.dll` into the PgTgBridge plugins folder (typically `C:\Program Files\PgTgBridge\plugins\`).

## Configuration

- **Connection:** Serial only (TCP is rejected at startup).
- **Plugin id:** `spe.spe-expert`
- Default **9600** baud; some setups use **115200** — match the amplifier / USB adapter.

## Emulator

`SpeEmulator` listens on a COM port, buffers RX bytes, matches **6-byte** SPE-style commands **anywhere** in the stream (not only at the end), discards leading garbage, and replies to **status poll** with a synthetic CSV line. Use with com0com or a hardware null-modem pair.

```text
dotnet run --project SpeEmulator -- COM9
dotnet run --project SpeEmulator -- --port COM9 --baud 9600
dotnet run --project SpeEmulator -- --port COM9 --tx --verbose
```

- **`--tx`** — CSV shows transmit (`T`) and non-zero forward power (meter checks).
- **`--verbose`** — log discarded prefixes and buffer trims.
- **`--help`** — full usage.

## Documentation

- `Docs/INSTALLATION_GUIDE.md` — PgTgBridge install, build, deploy script, serial configuration, emulator testing.
- `Docs/QA_TEST_HANDOFF.md` — **what to give QA/testers** (emulator vs real amp), checklists, `dotnet publish` for SpeEmulator, bug-report fields.
- `Docs/SPE_PROTOCOL.md` — transport, command bytes, CSV field notes.
- `Docs/ATTRIBUTION.md` — third-party references.

## Tests

```text
dotnet test SPEExpert.slnx
```
