# Google Play

How lintumi gets to the Play Store. Nothing has been submitted yet. Rules checked on 2026-12-25 against Google's help pages; open
them again before submitting. `H/n` = `https://support.google.com/googleplay/android-developer/answer/n`.

**The category is allowed:** a default SMS app may use the SMS permissions (H/10208820). Version 0.3.0 would be rejected for the
reasons in step 1.

## 1. Before submitting

Done in the code, not released yet:

- [x] **Ask before uploading texts.** A screen before the SMS role says what is sent, to where and why, with an explicit yes. Nothing goes up
      without it, nor before a device is linked. (H/10144311)
- [x] **Final privacy policy and terms,** linked in Settings and on the sign-in screen.
- [x] **A page to delete the account:** `/delete-account`. (H/13327111)
- [x] **Stop reading texts when the role is lost.**
- [x] **Delete what the policy says is deleted:** attachments go with their text, commands after 7 days.
- [x] **Build the bundle:** `./gradlew playBundle`, signed with the upload key. `dist` still signs the APK with the app key.

Still to do:

- [x] The server and the site are live since 2026-12-25, before the app, as they must be.
- [ ] **Wake the phone with Firebase, and drop the battery exemption.** Google does not accept `REQUEST_IGNORE_BATTERY_OPTIMIZATIONS` from a
      messaging app that can use FCM. If it works well enough, the foreground service and its permanent notification go too.
      To measure: Android may slow down high-priority messages that show no notification.
- [ ] If the foreground service stays: a "Stop" button, its declaration and its video. (H/13392821)
- [ ] Create the upload key.
- [ ] Test MMS on a real carrier, a restart, and the QR code with the camera. The reviewer will scan it.
- [ ] A lawyer reads the policy and the terms: company data, transfers abroad, who answers for data protection.

## 2. Decisions

| Decision     | Proposal                                                                                                                                                                   |
| ------------ | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Signing key  | Give Google the current key. Then the GitHub APK and the Play version update each other, and Google sign-in goes on. Final after the first open test or production release |
| Package name | `com.lintumi.app`. Forever                                                                                                                                                 |
| Price        | Free. Can never become paid                                                                                                                                                |
| Age          | 18 and over                                                                                                                                                                |
| Countries    | All, unless the final privacy policy needs a smaller list                                                                                                                  |
| Tracks       | Internal, then production. Our account is of an organization: the rule of 12 testers is only for personal ones (H/14151465)                                                |

## 3. In Play Console

1. Create app: name, package, English (US), App, Free, and the three declarations.
2. Change the signing key, before the first tester.
3. App content, with the answers below.
4. Store listing in English and Portuguese.
5. Internal test. Check the signature, Google sign-in, and GitHub over Play and back.
6. Production, and send for review: up to 7 days, and up to several weeks with SMS permissions (H/9214102).

Creating the app also registers the package for Android developer verification, in force in Brazil since 2026-09-30, also for APKs
from outside Play. Check there that the key of the GitHub APK is registered.

### Answers

| Form                                     | Answer                                                                                                                                                                                                                                               |
| ---------------------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| SMS                                      | Default SMS handler, and synchronization across devices if the form takes both                                                                                                                                                                       |
| Contacts                                 | To show who each text is from, for every number that comes in. A picker cannot do it. Mandatory on 2027-01-27 (H/16935362)                                                                                                                           |
| Foreground service                       | `remoteMessaging`: relays texts between the phone and the web client linked by QR code                                                                                                                                                               |
| Data safety: collected                   | Email, account id, installation id. For account management                                                                                                                                                                                           |
| Data safety: SMS                         | Contents, numbers and names, and the carrier, number and name of each SIM, are end-to-end encrypted, so they are not declared (H/10787469). The server does see time, direction and state of each text: declare "SMS or MMS" as optional, to be safe |
| Encrypted in transit / can be deleted    | Yes / yes, with the link to the page                                                                                                                                                                                                                 |
| Ads, news, financial, health, government | No                                                                                                                                                                                                                                                   |
| Reviewer                                 | Two or more accounts with email and password, because a second phone signs out the first. Steps in English: be the default SMS app, sign in, open lintumi.com/app, scan the code. Credentials go in the form, never here                             |

The video, with made-up texts: the screen that asks (refuse and accept), the SMS role, receiving and sending, linking by QR code, an answer
from the web.

### Words

Never "remote control": it is on Google's list of invalid uses. Say first that it is an SMS app.

|            | English                                                    | Portuguese                                                               |
| ---------- | ---------------------------------------------------------- | ------------------------------------------------------------------------ |
| Name (30)  | lintumi: SMS on your computer                              | lintumi: SMS no computador                                               |
| Short (80) | Your SMS app, also on your computer. End-to-end encrypted. | Seu app de SMS, também no computador. Com criptografia de ponta a ponta. |

Still to make: icon 512x512, feature graphic 1024x500, and at least 4 screenshots of 1080x1920 in each language, from `PreviewActivity`.

## 4. After the launch

- Switch the site and the README from "not on Google Play yet" to the store.
- Every release goes to Play too, with the same number: add it to `scripts/release.sh` and [releasing.md](releasing.md).
- April 2027: sign-in restored on a new phone (Restore Credentials) and screenshots for foldables.
