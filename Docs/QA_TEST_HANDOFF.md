# SPEExpert — Test team handoff

Use this document when giving **alpha/beta testers** everything they need to validate the plugin with **SpeEmulator** (no hardware) and with a **real SPE Expert** amplifier.

---

## 1. What to give the test team

| Deliverable | Purpose |
|-------------|--------|
| **`SPEExpert.dll`** (Release build) | Plugin loaded by PgTgBridge. Built at `SPEExpert\bin\Release\net10.0\SPEExpert.dll`. |
| **SpeEmulator** | Either the **`SpeEmulator`** project folder (they run `dotnet run --project SpeEmulator`) **or** a **published** folder (see section 4). |
| **`Docs/INSTALLATION_GUIDE.md`** | Install PgTgBridge, deploy DLL, configure serial, **install com0com**, run emulator. |
| **`Docs/SPE_PROTOCOL.md`** | Baud rates, command bytes, CSV fields; link to SPE’s PDF. |
| **`Docs/QA_TEST_HANDOFF.md`** (this file) | Scenarios, checklists, what to report. |
| **Version / commit** | Git tag, commit hash, or build number so bugs attach to the right build. |

Optional but useful:

| Deliverable | Purpose |
|-------------|--------|
| **`README.md`** | Quick overview and commands. |
| **Prebuilt zip** | Zip containing `SPEExpert.dll` + `Docs\` + `SpeEmulator\` source (or published emulator) to avoid Git for non-developers. |

**Not required on test PCs for normal runs:** .NET SDK — testers only need the **.NET 10 runtime** (usually installed with PgTgBridge) **unless** they run SpeEmulator via `dotnet run` without a published build (SDK then needed).

---

## 2. Prerequisites on each test machine

- **Windows 10/11 (64-bit)**.
- **PgTgBridge** installed from KD4Z (same major line you develop against).
- **Administrator** access at least once: copy **`SPEExpert.dll`** to `C:\Program Files\PgTgBridge\plugins\` (or run `scripts\Deploy-ToPgTgBridge.ps1`).
- **For emulator-only testing:** **com0com** (or another virtual COM pair) per **`INSTALLATION_GUIDE.md` section 6.1**.
- **For real-amp testing:** USB or RS-232 per SPE manual; **correct baud** (often **9600**; some setups **115200**). Only one app may own the COM port at a time (close SpeEmulator / other terminals).

---

## 3. Scenario A — Emulator (no SPE hardware)

**Goal:** Confirm PgTgBridge loads the plugin, serial connects, status/meters update from synthetic CSV.

1. Install/configure **com0com**; assign two COM names (e.g. **COM8** and **COM9**) to one pair.
2. Deploy **`SPEExpert.dll`**; restart PgTgBridge.
3. **Plugin Manager:** enable **SPE Expert Amplifier** (`spe.spe-expert`), **Serial**, **COM9** (or whichever side you give PgTg), baud **9600** (match emulator).
4. Start **SpeEmulator** on the **other** port, same baud:
   ```powershell
   dotnet run --project SpeEmulator -- --port COM8 --baud 9600
   ```
   Optionally add **`--verbose`** (buffer/command logs) or **`--tx`** (simulate TX + power in CSV).
5. **Expect:** Connection state **Connected** (or equivalent), forward power / SWR / temperature **non-stale** when **`--tx`** is used; operate/standby may toggle if exercised from the host.

**Pass criteria (suggested):**

- No startup exception (“serial only” misconfiguration is user error if TCP selected).
- Periodic status visible in UI/meters consistent with emulator CSV.
- No unbounded disconnect/reconnect loop at default poll interval.

---

## 4. Scenario B — Real SPE Expert amplifier

**Goal:** Validate against production hardware and firmware.

1. **Do not** run SpeEmulator on the same COM port as the amp.
2. Connect the amp per **SPE documentation** (USB vs rear serial — some models disable one when the other is in use).
3. Note the **COM port** and **baud** required by your unit (try **9600** first if unknown).
4. Deploy **`SPEExpert.dll`**; restart PgTgBridge.
5. **Plugin Manager:** **Serial**, correct **COM** and **baud**, save, enable plugin.
6. **Expect:** Status line parsing matches real CSV; operate toggle behavior matches SPE (toggle-based; may need multiple host actions if state was unknown at start).

**Pass criteria (suggested):**

- Stable connection at the chosen baud.
- Parsed fields (operate/TX, band, power, SWR, voltage, temp) plausible vs front panel or SPE display.
- Document any **model** (e.g. 1.3K-FA, 1.5K-FA) and **firmware** if available.

---

## 5. Publishing SpeEmulator for testers without the SDK

From the repo root, testers can run a **framework-dependent** publish (needs .NET 10 runtime, same as PgTg):

```powershell
dotnet publish SpeEmulator\SpeEmulator.csproj -c Release -o publish\SpeEmulator
```

Give them the **`publish\SpeEmulator`** folder; they run **`SpeEmulator.exe`** with the same arguments (`--port`, `--baud`, etc.).

For a **single-file** self-contained build (larger, no separate runtime), optional:

```powershell
dotnet publish SpeEmulator\SpeEmulator.csproj -c Release -r win-x64 --self-contained true -o publish\SpeEmulator-standalone
```

---

## 6. What to ask testers to report

For each run, capture:

| Item | Example |
|------|--------|
| **Build** | Commit / tag / DLL file date |
| **PgTgBridge** | Version |
| **Windows** | 10 vs 11, x64 |
| **Scenario** | Emulator vs real amp |
| **Amp model** | e.g. SPE 1.3K-FA, or “emulator only” |
| **COM + baud** | COM9 @ 9600 |
| **com0com** | Yes/No (emulator path) |
| **Result** | Pass / fail / partial |
| **Logs / screenshots** | PgTg log folder if applicable, Plugin Manager settings |

**Known MVP limits (set expectations):**

- **Software PTT** (`AmpCommand` TX/RX) is **not** mapped to SPE binary commands in this build; RF/hardware keying may be required.
- **SetFrequencyKhz** is **not** implemented for serial MVP.
- **Operate** uses a **toggle** when host request disagrees with last CSV state; edge cases may need a second toggle.

---

## 7. Related documents

- **`INSTALLATION_GUIDE.md`** — Full install path including com0com.
- **`SPE_PROTOCOL.md`** — Protocol reference and vendor PDF link.
- **`README.md`** — Shortcuts and emulator flags.
