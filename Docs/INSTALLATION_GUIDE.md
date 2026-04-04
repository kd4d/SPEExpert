# SPEExpert — Installation Guide

**Living document.** Update this file when PgTgBridge paths, UI labels, or packaging change.

| Revision | Date | Notes |
|----------|------|--------|
| 0.1 | 2026-03-23 | Initial: prerequisites, build, deploy, serial + Plugin Manager, com0com + SpeEmulator. |
| 0.2 | 2026-03-23 | Prerequisites expanded; **com0com** install steps, test-signing note, pairing/COM names. |

---

## 1. Prerequisites

### 1.1 Core (everyone building or running the plugin)

| Requirement | Notes |
|-------------|--------|
| **Windows 10/11 (64-bit)** | Same as [PgTgBridge](https://www.kd4z.com/downloads). |
| **Administrator rights** | Needed to deploy DLLs under **`Program Files`**, and to install the **com0com** kernel driver (if you use it). |
| **.NET 10 SDK** | Required to **build** this repository ([download](https://dotnet.microsoft.com/download)). The PgTgBridge installer normally installs the **.NET 10 runtime** needed to **run** the host. |
| **PgTgBridge** | Installed product (MSI), not only loose DLLs. Provides the host app and the **`PgTg*.dll`** files referenced at build time. |
| **This repository** | Root contains **`SPEExpert.slnx`**, **`SPEExpert/`** (plugin), **`SPEExpert.Tests/`**, **`SpeEmulator/`**. |

### 1.2 Optional (development without SPE hardware)

| Requirement | Notes |
|-------------|--------|
| **com0com** (or another virtual null-modem solution) | Lets you create a **virtual COM port pair** so **SpeEmulator** and **PgTgBridge** can talk on two different COM names. Not required for a **real** SPE USB/serial connection. See **section 6.1**. |
| **Git** | Optional; use it to clone or update this repo. |

### 1.3 Build-time DLL paths

Build-time references (must exist before `dotnet build`):

- `C:\Program Files\PgTgBridge\bin\PgTg.dll`
- `C:\Program Files\PgTgBridge\bin\PgTg.Common.dll`
- `C:\Program Files\PgTgBridge\bin\PgTg.Helpers.dll`

If those paths differ on your PC, edit **`SPEExpert\SPEExpert.csproj`** `HintPath` entries to match, then rebuild.

---

## 2. Install PgTgBridge

1. Open **[Downloads — KD4Z.COM](https://www.kd4z.com/downloads)**.
2. Download and install the current **PgTgBridge** MSI (run **as Administrator** if prompted).
3. Confirm the assemblies listed in section 1 exist.
4. Complete any first-run steps in **PgTgController** per the vendor documentation.

---

## 3. Build SPEExpert

From the repository root (folder containing **`SPEExpert.slnx`**):

```powershell
dotnet build SPEExpert.slnx -c Release
```

Output (typical):

`SPEExpert\bin\Release\net10.0\SPEExpert.dll`

### 3.1 Unit tests (optional)

Requires the same PgTg `HintPath` locations as the plugin project:

```powershell
dotnet test SPEExpert.slnx -c Release
```

Expect all tests to pass.

---

## 4. Deploy the plugin DLL

PgTgBridge loads third-party plugins from:

**`C:\Program Files\PgTgBridge\plugins\`**

Copying there requires **Administrator** rights.

### Option A — Deploy script (recommended)

1. Build **Release** (section 3).
2. Open **PowerShell as Administrator**.
3. Run:

```powershell
cd "<path-to-repo>\scripts"
powershell -ExecutionPolicy Bypass -File .\Deploy-ToPgTgBridge.ps1
```

The script copies `SPEExpert.dll` from `SPEExpert\bin\Release\net10.0\` into the plugins folder.

### Option B — Manual copy

Copy **`SPEExpert.dll`** from `SPEExpert\bin\Release\net10.0\` to **`C:\Program Files\PgTgBridge\plugins\`**.

Only **`SPEExpert.dll`** is normally required in `plugins\`; the host loads PgTg interfaces from its own `bin` folder at runtime.

---

## 5. Enable the plugin and configure serial

### 5.1 Restart PgTgBridge

After deploying a new DLL, restart **PgTgBridge** (tray app and/or Windows service per KD4Z documentation) so the host rescans plugins.

### 5.2 Plugin Manager

1. Open **PgTgController → Settings → Plugin Manager** (exact menu names may vary by version).
2. Select **SPE Expert Amplifier** (plugin id **`spe.spe-expert`**).
3. Set **connection type** to **Serial** (this plugin **rejects TCP** at startup).
4. Choose the **COM port** that matches your SPE USB/serial device (or the **second** port of a virtual pair when testing with **SpeEmulator**).
5. Set **baud rate** to match the amplifier or emulator (**9600** default; some setups use **115200** — see `Docs/SPE_PROTOCOL.md`).
6. Save settings and enable the plugin if there is a separate **Enabled** checkbox.

### 5.3 Physical SPE hardware

- Use the **RS-232** or **USB** connection method supported by your amplifier and the SPE manual.
- If **USB** is connected to the PC, the rear **serial** port behavior may be disabled on some models — follow SPE’s user manual.

---

## 6. Development testing (virtual serial pair + SpeEmulator)

Use this when you do **not** have SPE hardware: a virtual pair connects **SpeEmulator** (fake amplifier) to **PgTgBridge** (real host).

### 6.1 Install com0com (optional)

**com0com** is a free, open-source **null-modem emulator** for Windows: it creates virtual serial port **pairs** where bytes written to one side appear on the other. Official project: **[Null-modem emulator (com0com) on SourceForge](https://sourceforge.net/projects/com0com/)** — documentation and **`ReadMe.txt`**: [com0com.sourceforge.net](http://com0com.sourceforge.net/).

1. **Download** the current installer (**setup.exe**) from the [project files](https://sourceforge.net/projects/com0com/files/) on SourceForge.
2. **Run the installer as Administrator** and complete the wizard.  
   - On **x64 Windows Vista through Windows 11**, the stock driver is **test-signed**. Per the vendor **ReadMe**, you may need to enable test signing, **reboot**, then install:
     ```text
     bcdedit.exe -set TESTSIGNING ON
     ```
     Disabling test signing later: `bcdedit.exe -set TESTSIGNING OFF` (then reboot). Enabling test signing reduces boot security guarantees; use only if you accept that tradeoff for local development. Some community builds advertise **signed** drivers for newer Windows builds — check the SourceForge **Files** and **Discussion** sections if the default installer fails to load the driver (e.g. Code 52 in Device Manager).
3. After installation, you usually get **one pair** with internal names **CNCA0** and **CNCB0** (data written to one is read from the other). The installer may also offer **COM#**-style names via the **Ports class**; see below.
4. **Rename ports to COM numbers (recommended)** so PgTgBridge and the emulator can use familiar names like **COM10** and **COM11**:
   - Open the **Setup Command Prompt** shortcut from the Start Menu (under com0com), **as Administrator**.  
     That shortcut sets the working directory to the folder that contains **`com0com.inf`** (usually **`C:\Program Files (x86)\com0com`**).  
     If you run **`setupc.exe`** yourself (or type `install - -`), **cd to that folder first**. Running **`setupc`** from another directory (for example your git repo) produces **`SetupOpenInfFile(...\com0com.inf)` ERROR: 2 — The system cannot find the file specified** because Windows looks for **`com0com.inf` in the current directory**.
   - From PowerShell (Administrator), you can use: **`Set-Location "${env:ProgramFiles(x86)}\com0com"`** then run **`.\setupc.exe`** (see also **`scripts\Com0com-SetupCommandPrompt.ps1`** in this repo).
   - Example (assigns **COM8** and **COM9** — pick numbers not used by real hardware).  
     In **PowerShell**, you must run **`setupc.exe`** — a bare **`change`** command is Windows **`CHANGE.EXE`** (terminal services), not com0com:
     ```powershell
     .\setupc.exe change CNCA1 PortName=COM8
     .\setupc.exe change CNCB1 PortName=COM9
     ```
     Use **CNCA0** / **CNCB0** if that is the pair from `list` (your pair may be **CNCA1** / **CNCB1** after `install - -`).  
     In the Start Menu **Setup Command Prompt** (com0com), you type **`change`** only (that shell forwards to **`setupc`**):
     ```text
     change CNCA0 PortName=COM8
     change CNCB0 PortName=COM9
     ```
   - Alternatively use the **Setup** GUI shortcut (requires **.NET Framework 2.0 or later** on the machine, which current Windows versions satisfy).  
   - More commands (`install`, `list`, `help`): see the **ReadMe** and the **Setup Command Prompt** `help` output.
5. **Verify** in **Device Manager** under **Ports (COM & LPT)** that both COM ports appear and show no error.

**Alternatives:** If com0com does not work on your PC (driver policy, Secure Boot, etc.), search for other **virtual null-modem** or **virtual serial pair** tools that expose two COM ports on Windows; the SPEExpert workflow is the same: **emulator on one COM, plugin on the paired COM**.

### 6.2 Run SpeEmulator and PgTgBridge

1. After **section 6.1**, note two COM names that form one pair (e.g. **COM8** and **COM9**).
2. Start the emulator on **one** port:

```powershell
dotnet run --project SpeEmulator -- --port COM8 --baud 9600
```

3. In PgTgBridge (**section 5.2**), configure the SPE Expert plugin on the **other** port (**COM9**) with the **same baud rate**.

The emulator responds to the binary **status poll** pattern with a synthetic CSV line so you can verify connection, parsing, and meters without hardware.

**Useful SpeEmulator flags:**

- **`--tx`** — simulate transmit in the CSV (`T` + non-zero forward power) for meter checks.
- **`--verbose`** — log handled commands and buffer trims to the console.
- **`--help`** — full usage.

---

## 7. Troubleshooting

| Symptom | Things to check |
|---------|------------------|
| **Build fails** on missing `PgTg` | Install PgTgBridge or fix `HintPath` in `SPEExpert.csproj`. |
| **Plugin not listed** | DLL under `plugins\`, correct architecture, restart PgTgBridge. |
| **“Serial only” / exception** | Connection type must be **Serial**, not TCP. |
| **No status / no meters** | Baud rate matches both ends; COM port not open in another app; for hardware, cable and SPE serial/USB mode per manual. |
| **Permission denied on COM** | Close other programs using the port; run emulator once per port. |
| **com0com driver / Code 52 / port missing** | Driver blocked by Windows (signing, Secure Boot). See **section 6.1** (test signing, SourceForge discussion, or an alternative virtual serial pair). |
| **`SetupOpenInfFile(...\com0com.inf)` ERROR: 2** | **`setupc`** was run with the wrong **current directory**. **`cd`** to **`C:\Program Files (x86)\com0com`** (or use the Start Menu **Setup Command Prompt** / **`scripts\Com0com-SetupCommandPrompt.ps1`**) before **`install`** / **`change`**. |

For protocol details (command bytes, CSV fields), see **`SPE_PROTOCOL.md`**.

---

## 8. Related documents

- **`README.md`** — overview and quick commands.
- **`Docs/SPE_PROTOCOL.md`** — serial framing and CSV field notes (vendor PDF linked there).
- **`Docs/ATTRIBUTION.md`** — credits and references.
