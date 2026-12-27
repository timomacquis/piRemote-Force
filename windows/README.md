# πRemote for Windows

Extract the whole folder. Run **πRemote.exe**. Enter the Force IP and click **CONNECT**. The same button becomes green **DISCONNECT**. PIN keeps the panel above the official Akai Remote Screen.

Requires Windows 10/11, .NET Framework 4.8, the OpenSSH Client of Windows (Settings › Optional features), and the standalone πRemote addin installed on the Force. WSL and Python are not needed. No Commander app or addin is required.

Keep these files together: `πRemote.exe`, `πRemote.exe.config`, `piRemote.ico`, `Activate-Force.ps1`. The config enables sharp per-monitor DPI rendering. The IP address, the trusted device key and a small service backup are kept in `%LOCALAPPDATA%\PiRemote`.

## SSH setup

Enable SSH on the Force. On the first CONNECT, πRemote shows the fingerprint of the device key: compare it with the one of your Force, then choose TRUST. An unknown or changed key is never accepted silently, and the Force stays trusted when its IP address changes. If your device asks for an SSH key, the default keys of your Windows account are used. πRemote never asks for a password.

The official Remote Screen remains a separate app. Its Scale button switches between fit-to-window and native 1:1 display.

## Inactive addin

Normally the addin starts automatically with MPC; this was verified after a full reboot on the tested Force OS 3.10.1.12 installation. If CONNECT reports that the installed addin is inactive, it offers activation with a clear save-project warning. If accepted, it uses SSH to re-register the addin and restart MPC. It does not require Windows PowerShell script execution. A small service-configuration backup is kept in `%LOCALAPPDATA%\PiRemote` first.

If PowerShell blocks a downloaded script, review the archive and its origin, then use Windows Properties → Unblock on the ZIP before extracting, according to your local policy. The app does not change execution policy.

Optional PowerShell script (when your policy allows local scripts); the app itself does not need it:

```powershell
& '.\Activate-Force.ps1' -ForceIP 'YOUR_FORCE_IP'
```

It asks you to type YES after saving. No automatic activation occurs in the connection tests.

## Controls

- PLAY: green while inferred playing; STOP clears PLAY/REC.
- REC: rose red when record is armed; press PLAY if stopped.
- PIN: keeps the panel above the other windows.
- SHIFT/EDIT: apply once to the next hardware shortcut.
- EDIT PLUGIN: EDIT + the last selected track button.
- 01–08 / 09–16: request a bank change in Matrix. Track state is local; verify it after using the Force itself. The second bank still needs a device test with enough tracks.

Transport colours follow physical button events, not the audio engine. Clicking touchscreen transport controls may not update them. Disconnect stops the connection, not playback on the Force.

No transport/navigation commands are sent on connecting or reconnecting. Disconnect releases held navigation keys and closes only this app's SSH tunnel.

The standalone addin has been user-tested on Force OS 3.10.1.12; automatic startup after a full reboot was observed. The inactive-addin recovery path is guarded and tested offline, but its real MPC restart path remains a separate device check.


## FIND

FIND scans the current /24 portion of up to four active Windows Ethernet/Wi-Fi IPv4 networks, limited by the adapter mask. It checks SSH availability, then reads the host name of the devices you already trust. It never trusts a new device, activates the addin, sends commands or opens a connection. A new device is only listed: press CONNECT to check its key.

## Windows 0.2.0

- Uses the OpenSSH Client of Windows directly: WSL Ubuntu and Python are no longer needed.
- New π facade style. Same controls, same places.
- The connection closes with πRemote, even if the app stops unexpectedly.
- Works with the existing Force addin 0.1.0. Connection and FIND tested on Force Gen1.
