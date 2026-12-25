# lintumi for Windows

The plan, and then the reference, of the Windows app. The Mac app is the specification: what it does, says and
looks like is what this one does, unless this page says otherwise.

## Goal and scope

Release 0.2.0: a native Windows app, published together with Android and macOS under the same number.

In: linking with the QR code, conversations, search, codes, contacts, new text, reply, SIM choice, mark as read,
delete, unlink, the code pop-up, a tray icon with a panel, settings, start with Windows, both languages, light and
dark, installer, automatic updates.

Added after 0.3.0, as on the Mac: the SIMs by name, and notifications of Windows for the texts without a card.

Out, as on the Mac: sending pictures. Also out: ARM64, Microsoft Store.

## Shape

```
apps/windows/
  Lintumi.slnx, Lintumi.Portable.slnf   the filter leaves App out: it builds and tests on a Mac
  src/Lintumi.Core                      net10.0: LintumiKit in C# (API, crypto, store, sync, inbox, code detector)
  src/Lintumi.Desktop                   net10.0: screen models, settings, texts; no XAML types
  src/Lintumi.Updates                   net10.0: Velopack behind an interface
  src/Lintumi.App                       WinUI 3, thin; the only part that needs Windows
  tests/                                xUnit
  scripts/                              build.ps1 (Windows); pack.sh, sign.sh, publish.sh (Mac)
```

| Topic              | Decision                                                                                                                           |
| ------------------ | ---------------------------------------------------------------------------------------------------------------------------------- |
| Stack              | .NET 10, WinUI 3 unpackaged and self-contained, x64, Windows 10 1809 or later                                                      |
| Keys at rest       | DPAPI, current user, behind an interface in Core. Records are stored encrypted, as on the Mac                                      |
| Data               | `%LOCALAPPDATA%\lintumi Data`, outside the folder the installer owns                                                               |
| Closing the window | The app stays in the tray. "Quit" is in the tray menu                                                                              |
| Tray               | Left click: the panel of the Mac. Right click: Open, New text, Check for updates, Settings, Quit                                   |
| Pop-up             | Top right, never takes the focus; the copied code leaves the clipboard after 90 s and stays out of the clipboard history and cloud |
| Notifications      | Windows App SDK, for texts without a code or link card. The app registers itself at each start, and the uninstaller undoes it      |
| Updates            | Velopack feed on our own server, `https://lintumi.com/releases/windows/`: first check after 30 s, then every hour                  |
| Signing            | Azure Artifact Signing, from the owner's Mac. No credential on Windows or GitHub                                                   |
| Device kind        | `windows`, new in the contract                                                                                                     |

## Steps

1. Contract, API and Android accept the `windows` kind. The server goes live before the app.
2. Core, with the shared crypto vectors and live tests against the real API with a pretend phone.
3. App, screen by screen against the Mac app.
4. Installer, signing, feed, update.
5. Site, README, one version for all apps, release 0.2.0.

## Verification

- Core and Desktop tests on the Mac and on Windows; zero warnings.
- The app on a Windows machine, with screenshots of every screen, theme and language.
- Linked to a local API with the pretend phone: receive, reply, read, delete, unlink, code pop-up, offline.
- The signed installer marked as downloaded; every file `Valid`; an update from an older version; uninstall leaves the data.

## Risks

- The test machine is Windows Server 2025 without a GPU: it does not prove the look of Windows 11, nor ARM64.
- SmartScreen may still warn: a new app builds reputation with time.
