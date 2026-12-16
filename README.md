# PC Meters

Task Manager's performance meters as little bars in one Windows tray icon. Free and open source (MIT).

CPU, memory, each disk, network in and out, and each GPU, in Task Manager's order.

- **Hover** for live numbers and the programs using the most CPU and memory. Move onto the readout and it stays open.
- **Double-click** for a window with live bars and settings. Tick boxes choose which bars the icon shows.
- **Right-click** for the window, Task Manager or Exit.
- The icon **turns red**, with the culprit in yellow, when CPU or memory stay high for 5 seconds, or a GPU for a
  minute (limits and times are adjustable). A hidden bar still warns, and shows while it does. A sudden unexplained
  GPU warning is worth a look (a crypto miner is one cause), but this is a meter, not a malware scanner.
- Optionally **starts with Windows**, after a delay so it does not slow your sign-in.

No separate installer, no administrator rights, no account. It contacts nothing unless you ask: "Check for updates" in the window
is off by default, and "Check now" asks GitHub whether a newer release exists (it sends only what any web request
carries, such as your IP address and the program's name and version) and never downloads or installs anything.

## Requirements

Windows 11, or a Windows 10 version that .NET 11 supports, on an Intel/AMD (x64) or ARM64 PC.
A meter your PC cannot provide (for example GPU in some virtual machines) is simply left out.

## Download

Get `PcMeters-x64.exe` (most PCs) or `PcMeters-arm64.exe` from the
[latest release](https://github.com/mtranchi/PcMeters/releases/latest). It is one file of about
50 MB with everything inside.

## Use it

1. Run the downloaded file. Windows may warn you that the program is unrecognised, because it is not code-signed.
2. Click **Yes** to install it. It goes where per-user programs belong, appears in the Start menu, and you can
   delete the download. (**No** just runs it from where it is.)
3. It says when it is installed, and puts its icon by the clock. If you run it without installing, or cannot see
   it, click the `^` on the taskbar and drag the icon out.
4. Double-click it and set your internet speeds, so a full network bar means something.

**To update:** download the newer file and run it; it offers to update.

**To remove it:** Windows Settings, Apps, Installed apps, PC Meters, Uninstall. Settings stay in
`%APPDATA%\PcMeters`.

## Build it

Needs the .NET 11 SDK.

```powershell
dotnet test PcMeters.Tests
powershell -ExecutionPolicy Bypass -File Publish.ps1   # downloadable copies in dist\
powershell -ExecutionPolicy Bypass -File Install.ps1   # build, install for yourself and start
```
