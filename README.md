<div align="center">

<img src="docs/images/icon.png" alt="lintumi icon: a white bird on a teal square" width="128" height="128">

# lintumi

**Your phone's texts, on your computer.**

An SMS app for Android that you can also use from any browser, a Mac or a Windows PC.
Your phone sends and receives. Everything else is a remote control, encrypted end to end.

[![CI](https://github.com/christiancuri/lintumi/actions/workflows/ci.yml/badge.svg)](https://github.com/christiancuri/lintumi/actions/workflows/ci.yml)
[![License: AGPL-3.0](https://img.shields.io/badge/license-AGPL--3.0-0B7A75)](LICENSE)
![Platforms: Android, web, macOS, Windows](https://img.shields.io/badge/platforms-Android%20%C2%B7%20web%20%C2%B7%20macOS%20%C2%B7%20Windows-0B7A75)
![Encryption: end to end](https://img.shields.io/badge/encryption-end%20to%20end-FF8A3D)

**[Website](https://lintumi.com)** &nbsp;·&nbsp;
**[Open the web app](https://lintumi.com/app)** &nbsp;·&nbsp;
**[Android APK](https://github.com/christiancuri/lintumi/releases/latest)** &nbsp;·&nbsp;
**[Download for Mac](https://lintumi.com/releases/lintumi.dmg)** &nbsp;·&nbsp;
**[Download for Windows](https://lintumi.com/releases/windows/lintumi-setup.exe)**

<img src="docs/images/hero.webp" alt="lintumi in a browser with a list of conversations, the Android app in front of it, and the card with a sign-in code that the app shows on a computer" width="100%">

</div>

## Why

You are at the computer, and the bank texts a code to the phone in the other room. Or someone texts you, and you would rather answer on a real keyboard.

lintumi puts your phone's texts where you are working. It is open source, and the server in the middle only handles encrypted data: it cannot read a text, a number or a name.

## Get started

1. **Install lintumi on your Android phone.** Download the APK from the [latest release](https://github.com/christiancuri/lintumi/releases/latest). It is **not on Google Play yet**, so Android asks you to allow the install.
2. **Turn RCS off in Google Messages**, if you use it. RCS messages do not reach other SMS apps.
3. **Choose lintumi as your SMS app** and create an account.
4. **Open [lintumi.com/app](https://lintumi.com/app)**, or install the app for [Mac](https://lintumi.com/releases/lintumi.dmg) or [Windows](https://lintumi.com/releases/windows/lintumi-setup.exe).
5. **Scan the QR code** with lintumi on the phone. Your conversations appear.

| Where   | Needs                                                                                                        |
| ------- | ------------------------------------------------------------------------------------------------------------ |
| Android | Android 10 or later, and a SIM that can send texts                                                           |
| Web     | A current browser. It is tested in Chrome                                                                    |
| Mac     | macOS 26 or later, Apple silicon                                                                             |
| Windows | Windows 10 (version 1809) or later, x64. The app is new, so SmartScreen may ask before it runs the installer |

### Permissions, and why

- **Default SMS app:** Android gives new texts only to this app, and only this app may store them.
- **Contacts:** to show names in place of numbers.
- **Phone:** to know which SIMs you have.
- **Notifications:** for new texts, with a button to copy a code.
- **Camera:** only to scan the QR code of a device you link.
- **Run in the background:** to send what you write on another device while the phone is locked.

You can use the Android app without an account. Only linked devices need one.

## Features

- **Read, reply and start texts** from the browser, the Mac or Windows. They leave from your phone, with your number.
- **Codes, one click away.** lintumi finds the sign-in code in a text. On a Mac or a Windows PC, a short sound plays and a small card shows it over any app; one click copies it, and the clipboard clears after 90 seconds.
- **Two SIMs.** Pick the SIM for each text, on the phone or on the computer.
- **Pictures and groups** through MMS.
- **Search** people and texts. It runs on your device, over decrypted texts.
- **Honest status.** Sending, sent, delivered, not sent. If the phone stopped halfway, lintumi says it does not know, and never sends twice by itself.
- **Works with the phone away.** What you write waits up to 24 hours for the phone to come back.
- **Linked devices in one list.** Unlink any of them from the phone.
- **Light and dark,** in English and Brazilian Portuguese.

## Screenshots

All names, numbers and texts are invented.

<table>
  <tr>
    <td width="50%"><img src="docs/images/web-light.webp" alt="Web app in light mode: the sections, the list of conversations and a conversation with Marina Sales"></td>
    <td width="50%"><img src="docs/images/web-dark.webp" alt="Web app in dark mode: a text from Banco Aurora with its code and a button to copy it"></td>
  </tr>
  <tr>
    <td align="center"><sub>Web app</sub></td>
    <td align="center"><sub>A code, in dark mode</sub></td>
  </tr>
  <tr>
    <td><img src="docs/images/mac-light.webp" alt="Mac app in light mode with the list of conversations and an open conversation"></td>
    <td><img src="docs/images/mac-dark.webp" alt="Mac app in dark mode and in Portuguese"></td>
  </tr>
  <tr>
    <td align="center"><sub>Mac app</sub></td>
    <td align="center"><sub>Mac app, dark, in Portuguese</sub></td>
  </tr>
  <tr>
    <td><img src="docs/images/windows-light.webp" alt="Windows app in light mode with the list of conversations and a conversation with Marina Sales"></td>
    <td><img src="docs/images/windows-link.webp" alt="Windows app: Link this PC to your phone, with three steps and a QR code"></td>
  </tr>
  <tr>
    <td align="center"><sub>Windows app</sub></td>
    <td align="center"><sub>Linking a Windows PC</sub></td>
  </tr>
  <tr>
    <td><img src="docs/images/web-link.webp" alt="Link this browser to your phone: three steps and a QR code"></td>
    <td><img src="docs/images/site.webp" alt="The home page of lintumi.com with the buttons to download for Android, Mac and Windows"></td>
  </tr>
  <tr>
    <td align="center"><sub>Linking a browser</sub></td>
    <td align="center"><sub>lintumi.com</sub></td>
  </tr>
</table>

<table>
  <tr>
    <td width="33%"><img src="docs/images/android-inbox.webp" alt="Android app: Messages, with the latest code on top and the list of conversations"></td>
    <td width="33%"><img src="docs/images/android-chat.webp" alt="Android app: a conversation with Marina Sales, with the SIM next to the send button"></td>
    <td width="33%"><img src="docs/images/android-code.webp" alt="Android app: a text from Banco Aurora with its code and a Copy button"></td>
  </tr>
  <tr>
    <td align="center"><sub>Messages</sub></td>
    <td align="center"><sub>Conversation</sub></td>
    <td align="center"><sub>A code</sub></td>
  </tr>
  <tr>
    <td><img src="docs/images/android-inbox-dark.webp" alt="Android app in dark mode and in Portuguese"></td>
    <td><img src="docs/images/android-devices.webp" alt="Android app: Linked devices, with a Mac and two browsers, each with an Unlink button"></td>
    <td><img src="docs/images/mac-menu-dark.webp" alt="The panel of the Mac app in the menu bar: recent codes and conversations, in dark mode and in Portuguese"></td>
  </tr>
  <tr>
    <td align="center"><sub>Dark, in Portuguese</sub></td>
    <td align="center"><sub>Linked devices</sub></td>
    <td align="center"><sub>Mac menu bar</sub></td>
  </tr>
</table>

<table>
  <tr>
    <td align="center">
      <img src="docs/images/mac-code.webp" alt="The card of the Mac app: Banco Aurora, to SIM 1, 482 913, and a Copy Code button" width="360"><br>
      <sub>The card that shows up when a code arrives, on the Mac</sub><br><br>
      <img src="docs/images/windows-code.webp" alt="The card of the Windows app: Banco Aurora, to SIM 1, 482 913, and a Copy Code button" width="360"><br>
      <sub>and on Windows</sub>
    </td>
    <td align="center">
      <img src="docs/images/windows-panel.webp" alt="The panel of the Windows app in the tray: recent codes and conversations, in dark mode" width="300"><br>
      <sub>Windows tray, dark</sub>
    </td>
  </tr>
</table>

## How it works

```mermaid
flowchart LR
    N(["Mobile network"]) <-->|"SMS · MMS"| P["Android phone<br/>makes and keeps the key"]
    P <-->|"encrypted"| S["Server<br/>stores and forwards"]
    S <-->|"encrypted"| W["Web app"]
    S <-->|"encrypted"| M["Mac and Windows apps"]
    P -.->|"QR code: hands over the key,<br/>locked for that device"| W
    P -.-> M
```

1. **The phone makes the key.** It encrypts each text, number, name and file before it leaves the phone.
2. **Linking hands the key over.** The browser or the app on the computer shows a QR code with a public key and a one-time secret. The phone scans it and answers with the account key, locked so that only that device can open it. The secret in the QR code never goes through the server, so the server cannot take the device's place.
3. **A text arrives.** The phone stores it, encrypts it and sends it to the server, which tells the linked devices that something changed. They fetch it and decrypt it.
4. **You reply.** The browser or the app on the computer encrypts the text and queues it. The phone fetches it, checks it, sends it through your carrier and reports what happened.
5. **You unlink a device.** Its access ends at once, and the phone makes a new key for what comes next.

The whole protocol is in [docs/api.md](docs/api.md), with [test vectors](packages/common/vectors/crypto.json) that the TypeScript, Kotlin, Swift and C# code must all pass.

## Privacy & security

- **Encrypted end to end:** AES-256-GCM for the data, P-256 key agreement and HKDF for linking.
- **No ads, no analytics, no trackers.** The site and the web app load nothing from other companies.
- **Accounts** use an email and a password, or Google. Passwords are stored as argon2id hashes, with a pepper that is not in the database. With Google, the server stores the id of your Google account and your email, and no password.
- **Deleting your account** in the Android app deletes everything the server has. The texts on your phone stay there.

What you should know before you trust it:

- **The server sees some things.** Your email address, the id of your Google account if you sign in with it, the names of your devices and when they were active; for each text, when it moved, its size, whether it came in or went out, its status, and an opaque id that groups a conversation. Never the words, the number or the name.
- **The web app's code comes from our server.** Encryption protects you from someone who reads the database, but each time you open the page you trust the server to send the right code. The Android, Mac and Windows apps do not have this limit. Neither does [your own server](#self-hosting).
- **On Windows, your account is the lock.** Windows protects the key for your user account, so another program that you run could ask for it too.
- **SMS itself is not encrypted.** Your carrier, and the other person's, can read texts as always.
- **No RCS.** Android has no public way for other apps to use it.
- **No iPhone.** iOS does not let apps read or send your texts.
- **No independent audit yet.**

Found a problem? See [SECURITY.md](SECURITY.md).

## Tech stack

| Part                                 | Stack                                                                     |
| ------------------------------------ | ------------------------------------------------------------------------- |
| [`apps/android`](apps/android)       | Kotlin, Jetpack Compose (Material 3), WorkManager, OkHttp, SQLite         |
| [`apps/web`](apps/web)               | Vite, React 19, TypeScript, Tailwind CSS 4, Base UI, IndexedDB, WebCrypto |
| [`apps/macos`](apps/macos)           | Swift 6, SwiftUI and AppKit, CryptoKit, Sparkle                           |
| [`apps/windows`](apps/windows)       | C#, .NET 10, WinUI 3, Velopack                                            |
| [`apps/api`](apps/api)               | Node 26, Fastify 5, MongoDB, server-sent events, argon2, zod              |
| [`packages/common`](packages/common) | The contract in zod, the encryption in WebCrypto, test vectors            |

## Repository layout

```
apps/
  android/          the SMS app (its own Gradle project)
  api/              accounts, linking, encrypted sync, queue of texts to send
  macos/            menu bar app (Xcode project made by xcodegen)
  web/              landing page and web app
  windows/          tray app: C#, with everything but the windows also building on a Mac
packages/common/    shared contract, encryption and test vectors
packages/tsconfig/  shared TypeScript settings
deploy/             production compose, Caddy, scripts, self-hosting notes
docs/               api.md (contract), plan.md (roadmap), releasing.md, windows.md, images
```

## Development

Needs Docker and pnpm. pnpm downloads the right Node version by itself.

```sh
pnpm install
pnpm dev                        # makes apps/api/.env, starts MongoDB, runs the API on :3100 and the web on :5180
pnpm -F @lintumi/web phone      # a pretend phone with invented texts, to link a browser without Android
```

| Command                    | What                                                                    |
| -------------------------- | ----------------------------------------------------------------------- |
| `pnpm check`               | Lint, format, types, unit tests and builds: no database                 |
| `pnpm test:integration`    | The API against the local MongoDB (`pnpm db:up` first)                  |
| `pnpm -F @lintumi/web e2e` | The built web app in Chrome, with its own API and pretend phone (macOS) |
| `pnpm lint:fix`            | Fixes what oxlint can fix                                               |
| `pnpm format`              | Formats with oxfmt                                                      |
| `pnpm db:up`, `db:down`    | Starts and stops MongoDB on 127.0.0.1:27117                             |

**Android** needs the Android SDK:

```sh
cd apps/android
./gradlew :app:installDebug     # talks to http://localhost:3100
adb reverse tcp:3100 tcp:3100   # makes that address reach your computer over USB
```

On the same network, the phone also reaches the API at `http://<this computer>:3100`.

**macOS** needs Xcode, xcodegen and swiftlint. `make run` in `apps/macos` runs the app against the local API, and `make demo` runs it with invented data. More in [its README](apps/macos/README.md).

**Windows** needs the .NET 10 SDK. Everything but the windows themselves also builds and tests on macOS:

```sh
cd apps/windows
dotnet test Lintumi.Portable.slnf
```

The app itself builds on Windows with `scripts/build.ps1`. How it is put together: [docs/windows.md](docs/windows.md).

**Releases:** Android, macOS and Windows always go out together, with the same version number. How: [docs/releasing.md](docs/releasing.md).

How to work on the code: [CLAUDE.md](CLAUDE.md), [docs/api.md](docs/api.md) and the README of each app. What comes next: [docs/plan.md](docs/plan.md).

## Deployment

Production is one Docker Compose stack: the API, the web app and Caddy behind a Cloudflare Tunnel, with no open ports. The runbook is in [deploy/README.md](deploy/README.md).

## Self-hosting

You can run your own server. There is no ready-made bundle: you own the setup, the updates and the backups. You need a machine with **Docker**, **MongoDB 8** as a replica set, a **domain with HTTPS**, and to point the apps at your address. The steps are in [deploy/README.md](deploy/README.md#self-hosting).

## Contributing

Issues and pull requests are welcome. Please open an issue before a large change, and **never paste real texts, numbers or codes** in one. Commits follow [Conventional Commits](https://www.conventionalcommits.org); husky formats, lints and checks the message before each commit. If you change the API, change [`docs/api.md`](docs/api.md) and `packages/common` together, then every client that uses it.

## License

[AGPL-3.0](LICENSE). If you run a modified lintumi as a service, you must offer its source code to the people who use it, under the same license.

<div align="center">
<sub>Made with ♥ in Brazil</sub>
</div>
