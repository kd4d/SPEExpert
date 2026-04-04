# RadioDiscoveryStub

Small **UDP broadcaster** that sends a **FlexRadio-style discovery** string so **PgTgBridge** (and similar clients) can **see a fake radio** on the LAN.

## What this is not

- **Not** a full **SmartSDR** or **Flex** radio emulator.
- **Does not** speak the **TCP API**, **VITA-49**, or **meter** protocols. PgTg may still show **no meters / disconnected radio client** until something implements that stack (or you use real hardware / vendor tools).
- **Does not** replace **com0com** for the SPE Expert **serial** link.

## When it helps

- Verify that **discovery** lists show an **“EMU-…”** style device.
- Pair with **Wireshark** on UDP **4992** to compare packets to a real radio.

## Run

From the repo root:

```powershell
dotnet run --project RadioDiscoveryStub -- --verbose
```

Options: `--udp 4992`, `--interval 1000`, `--api-port 4991`, `--once`.

## References

- Flex **Discovery protocol**: [SmartSDR API wiki — Discovery](https://wiki.flexradio.com/flexradio/smartsdr-api-docs/Discovery-protocol)
- **PgTgBridge** listens for discovery on UDP **4992** (see your service log).

Adjust the payload in `Program.cs` if your bridge expects **VITA-wrapped** discovery instead of plain text (newer Flex builds may differ).
