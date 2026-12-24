# Releasing

**Every release has Android, Mac and Windows, with the same number, even when only one of them changed.**
`scripts/release.sh` refuses anything else.

The `VERSION` file at the root has the number, and the builds of the three apps read it. The API and the site show the one
in their `package.json`, which must be the same.

## Steps

1. Write the new number in `VERSION` and its section in `CHANGELOG.md`: one for all the apps, for the people who use
   them. The update window of the Mac app and the GitHub release show it as it is. Write the number in
   `apps/api/package.json` and `apps/web/package.json` too: CI fails when they differ.
2. Commit, push to `main` and wait for a green CI.
3. If the server or the site changed, deploy it first (`deploy/publish.sh`). An app must never need a server that is not
   live yet.
4. Build the three from that commit. Nothing is uploaded yet.

   | App     | Command                                           | File                                              |
   | ------- | ------------------------------------------------- | ------------------------------------------------- |
   | Android | `cd apps/android && ./gradlew dist`               | `apps/android/dist/lintumi-X.Y.Z.apk`             |
   | Mac     | `cd apps/macos && make release`                   | `apps/macos/build/release/dist/lintumi-X.Y.Z.dmg` |
   | Windows | `build.ps1` on Windows, then `pack.sh` on the Mac | `apps/windows/artifacts/release/X.Y.Z/`           |

5. `DRY_RUN=1 scripts/release.sh` checks everything and lists all that is missing.
6. `scripts/release.sh` publishes.

The Windows scripts are in `apps/windows/scripts` and say at the top how to use them. The very first Windows version
needs `--first-windows-release`, in the check too.

The script cannot tell which commit a file was built from: that is up to step 4.

## What the script does

It checks first: on `main`, no changes without a commit, pushed, CI green, a version newer than the live ones, notes, and
the three files with the right version and signature. Any problem, and it publishes nothing. Then, in this order:

1. The GitHub release `vX.Y.Z` as a draft, with the APK, the DMG, the Windows setup and `checksums.txt`.
2. The Mac download and its update feed, on lintumi.com/releases.
3. The Windows download and its update feed, on lintumi.com/releases/windows.
4. The GitHub release goes public. That makes the tag.

If it stops halfway, fix the cause and run it again: what is already live is checked, not sent again. A version that is
live never changes. If it has a problem, release the next number.

`scripts/test-release.sh` tests the script with a pretend GitHub. Run it after a change here.

It needs `gh` with a login, SSH to the server, the Sparkle key in the login keychain, and the signing accounts of each
app. No credential is in the repository or in CI.

## Windows

Windows only builds. Signing and packing happen on the owner's Mac, so no credential reaches GitHub or a Windows machine.

1. Build the unsigned app, in one of two ways:
   - The **Windows** workflow of GitHub Actions makes it on every change. Take the run of the commit to release:
     `gh run download <run-id> --name lintumi-windows-unsigned --dir apps/windows/artifacts/build`.
   - On a Windows machine with the .NET SDK of `apps/windows/global.json`: `apps/windows/scripts/build.ps1`. Copy the
     folder `apps/windows/artifacts/build/X.Y.Z` to the same place on the Mac.
2. `apps/windows/scripts/pack.sh` signs what has no signature yet, makes the installer and the update packages with
   [Velopack](https://velopack.io), and checks every signature.
3. Install `apps/windows/artifacts/release/X.Y.Z/lintumi-setup.exe` on a Windows machine before publishing.

`scripts/release.sh` then calls `apps/windows/scripts/publish.sh`.

### What is on the server

| File in `/releases/windows`         | Rule                                                               |
| ----------------------------------- | ------------------------------------------------------------------ |
| `releases.win-x64.json`             | The feed the app reads. Lists every version. Uploaded last         |
| `Lintumi-X.Y.Z-win-x64-delta.nupkg` | Never replaced or deleted: an app that skipped versions needs them |
| `Lintumi-X.Y.Z-win-x64-full.nupkg`  | Never replaced. The current and the previous one stay              |
| `lintumi-setup.exe`                 | The newest installer, under a name that never changes              |

Never use a version number again, not even one that was withdrawn: installed apps patch from their own copy of it.

A missing feed is an error, because a new one would drop every older version. Only the first release starts it, with
`--first-release` for `pack.sh` and `--first-windows-release` for `scripts/release.sh`.

### Signing

Azure Artifact Signing: the key never leaves Azure. Once per Mac:

```bash
brew install azure-cli jsign osslsigncode jq
dotnet tool install -g vpk --version <the Velopack version in apps/windows/Directory.Packages.props>
az login        # a user with the role "Artifact Signing Certificate Profile Signer"
```

and write `.azure-signing` at the root of the repository, which git ignores. `pack.sh` lists its three keys. The files of
.NET and of the Windows App SDK keep Microsoft's signature. SmartScreen can still warn about a new app, as it did in the
rehearsal of 0.2.0: "More info" shows the publisher and "Run anyway". Its reputation
grows with time, and belongs to the publisher, so always sign with the same profile.

### Taking a version back

Apps never go back to a lower version. The fix is always a new, higher version. To stop more people from getting the bad
one meanwhile, take it out of the feed and put back the previous installer, which is still in
`apps/windows/artifacts/release/X.Y.Z`. Leave the packages of the bad version alone.

### Rehearsing an update

`FEED_URL=http://127.0.0.1:<port> apps/windows/scripts/pack.sh <build folder> --out <folder>` packs against a feed on this
machine, with any version. `publish.sh` refuses the result. An installed app reads such a feed with
`Lintumi.exe --update-feed http://127.0.0.1:<port>`: only plain `http` to the same machine is accepted.

`apps/windows/scripts/test-publish.sh` tests `publish.sh` without the server.
