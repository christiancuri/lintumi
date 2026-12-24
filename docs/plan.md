# Roadmap

What lintumi is: an SMS app for Android that you can also use from a browser,
a Mac or a Windows PC. The phone sends and receives; every other client is a remote control.

Updated 2026-12-24. Version 0.2.0.

## Status

| Part             | State                                                                                        |
| ---------------- | -------------------------------------------------------------------------------------------- |
| Contract and API | Done: accounts, linking, encrypted sync, queue of texts, event stream                        |
| Encryption       | Done: TypeScript, Kotlin, Swift and C# pass the same test vectors                            |
| Android          | Works on a real phone. Shared as an APK; not on Google Play yet                              |
| Web app and site | Built. Tested end to end in Chrome with a pretend phone, not yet with a real one             |
| macOS            | Built. Tested against the API with a pretend phone, not yet with a real one. Direct download |
| Windows          | New in 0.2.0: see [windows.md](windows.md). Direct download                                  |

### Checked on a real phone (Android 17, two SIMs)

- The default SMS role, linking, 90 days of encrypted sync, unlinking, signing out.
- A text sent from a linked client reached the phone in 0.35 s, was sent in 1.6 s
  and delivered in 3.1 s (API over USB).
- Incoming texts are stored and synced, with the code button in the notification,
  also in forced Doze.

### Not checked yet

- MMS on a real carrier.
- Restarting the phone, sending in Doze over a real network, a night of normal use.
- Scanning the QR code with the camera.
- The web app in Safari and Firefox.
- The Windows app on Windows 11 with a graphics card.
- Android's limit on how many texts an app may send in a short time.

## Next

- [ ] Finish the list above, with the web, Mac and Windows apps linked to a real phone.
- [ ] Google Play: a closed test first, then the public listing. Until then, the APK
      is on GitHub.
- [ ] Wake the phone through Firebase Cloud Messaging. The API can already do it;
      the Android app keeps an event stream open instead.
- [ ] Final privacy policy and terms. The ones on the site are drafts.

## Not planned for v1

RCS (Android has no public API for it), iPhone (iOS does not allow it), web
notifications with the tab closed, scheduled texts, Windows on ARM, the Microsoft Store.

## Decisions

| Topic             | Decision                                                            |
| ----------------- | ------------------------------------------------------------------- |
| Role on the phone | lintumi is the default SMS app                                      |
| Encryption        | End to end from day one; the server never holds the key             |
| Clients           | Android, web, macOS, Windows                                        |
| Releases          | Android, macOS and Windows go out together, with one version number |
| Languages         | English and Brazilian Portuguese, in every client and on the site   |
| Brand             | Bird mark, teal `#0B7A75`; orange `#FF8A3D` is kept for codes       |
| License           | AGPL-3.0                                                            |
| Tooling           | pnpm, turbo, oxlint (type-aware), oxfmt                             |

### Encryption

- The phone creates the account key and is the source of truth. A lost key is not
  lost data: link again and sync from the phone.
- The QR code holds a public key and a one-time secret, never the account key.
- Outgoing texts are encrypted and authenticated too, with an id and an expiry, so
  the server cannot forge or replay one.
- Unlinking a device makes a new key for the ones that remain.
- Search runs on the client, over decrypted texts.

The protocol is in [api.md](api.md).

### Android

- As the default app it writes every message to the system's SMS store, so nothing
  is lost if the user goes back to another app.
- No double sends: the id of a text is stored before sending. After a crash in
  between, its status is "uncertain" and nothing is sent again without the user.
- No lost messages: a periodic pass compares the phone with the server.
- Setup asks the user to turn RCS off in Google Messages first.

### Languages

- Default is the language of the system or the browser, with a choice in settings.
- The API returns error codes, never text for the user.
- Portuguese runs longer: check every screen in both.

## Risks

- **Google Play may refuse an app that reads texts.** Being the default SMS app is a
  permitted use, but it needs a review. The APK on GitHub is the fallback.
- **Phone makers stop background work.** Setup asks for the battery exemption.
- **MMS differs by carrier.**
