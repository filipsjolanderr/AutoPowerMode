# AutoPowerMode

A lightweight, **0% idle CPU** Windows 11 system-tray utility (.NET 11) that automatically switches your PC between **maximum desktop power efficiency** and **peak gaming performance** — including CPPC2 EPP, core parking, CPU boost mode, PCIe ASPM, and multi-monitor refresh rates.

## Why?

Modern desktop CPUs (like AMD Ryzen 7000/X3D) and GPUs (like Radeon RX 6000/7000) waste significant power at idle when Windows keeps cores unparked, boost aggressive, PCIe ASPM moderate, and high-refresh monitors preventing VRAM from clocking down.

**AutoPowerMode** stays completely asleep on Windows' event-driven foreground hook (`SetWinEventHook`) and kernel process wait handles (`WaitForSingleObject`) — **zero polling timers** — and flips all knobs automatically when a game launches and exits:

| Setting | Desktop: Efficiency | Desktop: Ultra-Eco *(optional)* | In-Game: Peak Performance *(auto)* |
| :--- | :--- | :--- | :--- |
| **Windows Power Mode** | Best Power Efficiency | Best Power Efficiency | **Best Performance** |
| **PCIe ASPM** | Max Power Savings (`2`) | Max Power Savings (`2`) | **Off (`0`)** |
| **CPPC2 EPP** | `80%` *(efficiency)* | `90%` *(max efficiency)* | **`0%`** *(instant response)* |
| **Core Parking Min Cores** | `10%` *(parks idle cores)* | `5%` *(aggressive parking)* | **`100%`** *(all cores unparked)* |
| **CPU Boost Mode** | `Efficient Enabled` (`3`) | `Disabled` (`0`) | **`Aggressive` (`2`)** |
| **Display Refresh Rates** | e.g. `144 Hz` / `120 Hz` | e.g. `144 Hz` / `120 Hz` | **Full `280 Hz` / `360 Hz`** |

## Features

- **Zero-polling detection:** Uses `SetWinEventHook(EVENT_SYSTEM_FOREGROUND)` + kernel `WaitForSingleObject` on tracked game PIDs.
- **Smart game detection:** Matches configured `[GameFolders]`, `[GameExes]`, Windows `GameConfigStore`, and Windows Graphics Settings (`GpuPreference=2`), while filtering out launchers, overlays, and crash handlers (`[IgnoreExes]` + helper substring blocklist).
- **Multi-game safe:** Stays in Peak Performance until *all* detected games exit (with a 4-second grace period for launcher handoffs).
- **Multi-user & Fast User Switching aware:** Per-user logs under `%LOCALAPPDATA%\AutoPowerMode\` and automatic pause/resume on `SessionSwitch` events.
- **Tray menu & CLI:** Toggle Auto Mode, Ultra-Eco, Auto Display Hz, or Manual overrides from the tray icon, or invoke via CLI:
  - `--efficiency`, `--ultra-eco`, `--balanced`, `--performance`, `--status`

## Setup & Build (.NET 11)

Requires the **.NET 11 SDK** (`net11.0-windows`).

```powershell
# 1. Copy the example config and customize your game folders & refresh rates
Copy-Item config.example.txt config.txt

# 2. Run the 121-test xUnit suite (parameterized & boundary tests)
dotnet test

# 3. Publish single-file executable
dotnet publish AutoPowerMode.csproj -c Release -o publish
```

## Auto-Start on Login

For all users (run in an elevated PowerShell):

```powershell
Set-ItemProperty -Path "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Run" `
  -Name "AutoPowerMode" -Value '"C:\Users\Public\AutoPowerMode\AutoPowerMode.exe"'
```

## License

MIT
