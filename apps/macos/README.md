# lintumi for macOS

A native menu bar app: codes from your phone in a card over any app, and a window with your conversations. Swift 6, SwiftUI and AppKit, macOS 26 or later, Apple silicon.

## Build

Needs Xcode, `xcodegen` and `swiftlint` (Homebrew). The Xcode project is generated from `project.yml`.

| Command | What it does |
| --- | --- |
| `make run` | Debug build, against the API at `http://localhost:3100` (`pnpm dev`) |
| `make demo ARGS="--window settings --theme dark"` | The app with invented data, without server, phone or Keychain. Options in `Lintumi/Debug/Demo.swift` |
| `make test` | Unit tests of the package |
| `make test-live` | The whole way against the local API, with a pretend phone and made-up data |
| `make lint` | SwiftLint, and every string in English and Portuguese |
| `make build-release` | Optimized build for this Mac, not notarized |

Put your Apple team id in `.team-id` (ignored by git) or in `$TEAM_ID`. Without it the app is signed ad hoc, without the hardened runtime.

## Layout

- `Packages/LintumiKit`: everything without a window, with its tests. Encryption, API, sync, store, code detection, pop-up rules, clipboard.
- `Lintumi`: the app. Windows, menu bar, pop-up card, settings, strings.

## How it works

- The Mac shows a QR code. The phone scans it and answers with the account key, encrypted for this Mac. The protocol is in `docs/api.md`; the tests read `packages/common/vectors`.
- The session and the keys stay in the Keychain. Texts stay on disk as the server sends them, encrypted. Times, ids and read marks are not.
- Only one copy runs at a time: two would use the same refresh token, and the server would end the session.
- A text is shown as sent only after the phone says so.
- Codes and links show the card. Other texts are notifications of macOS, which stay on this Mac; the demo never shows them.
- Archive exists only on this Mac.

## Release

All the apps come out together, with the number of the root `VERSION` file: see [docs/releasing.md](../../docs/releasing.md).

- `make release` makes a signed and notarized DMG and a zip in `build/release/dist`. It needs the team id, an Apple account in Xcode and the `apple-notary` profile of notarytool.
- `make publish` signs the update, adds it to the feed and copies everything to `/opt/lintumi/releases` on the server, the feed last. `DRY_RUN=1` stops before the copy. The root `scripts/release.sh` runs it.

Installed copies read `https://lintumi.com/releases/appcast.xml` every hour. `https://lintumi.com/releases/lintumi.dmg` is always the newest version.

Updates are signed with the key of `make sparkle-key`, in the login keychain. Without that key nobody can be updated again: keep a copy.
