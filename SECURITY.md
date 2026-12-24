# Security

lintumi handles people's texts and sign-in codes. Thank you for looking.

## Report a problem

Please **do not open a public issue**. Report it in private through
[GitHub Security Advisories](https://github.com/christiancuri/lintumi/security/advisories/new).

Tell us what an attacker can do, how to repeat it, and which part and version it
affects. Use invented data: never send real texts, phone numbers, codes, keys or tokens.

Test only with your own account and devices, or on a server you run yourself
([Development](README.md#development)). Please do not test `lintumi.com` with load or
with other people's accounts.

## Versions

Only the latest release of each app and the code in `main` get fixes.

## Known limits

These are by design and described in the
[README](README.md#privacy--security):

- The server sees times, sizes, directions, statuses and an opaque conversation id.
- The web app's code is served by the same server that stores the encrypted data.
- SMS and MMS are not encrypted between the phone and the carrier.
- On Windows the key is protected with the user's account (DPAPI): another program
  running as that user can ask for it.
- Whoever has an unlocked linked device can read the texts on it.
