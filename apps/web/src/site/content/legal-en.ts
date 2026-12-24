/**
 * Drafts. They say what the code does and nothing else: check them against
 * apps/api/src/infra/db.ts whenever that changes, and have a lawyer read them
 * before the release.
 */

export interface LegalPage {
  title: string;
  description: string;
  /** What is missing before this can be published. */
  draftNote: string;
  sections: { title: string; text?: string; points?: string[] }[];
}

export interface LegalPages {
  privacy: LegalPage;
  terms: LegalPage;
}

export const legalEn: LegalPages = {
  privacy: {
    title: "Privacy policy",
    description: "What lintumi's server stores, and what it cannot see.",
    draftNote:
      "This is a draft, not a policy in force. It describes what the software does today. Still missing: who is responsible for the service, how to contact them, where the servers are, the legal basis and your rights under the law, and a legal review.",
    sections: [
      {
        title: "What we cannot see",
        text: "Your phone encrypts the words of your texts, the phone numbers, the names of contacts and the files before they leave it. The key goes from the phone to each device you link through a QR code. It is never sent to our server in a form the server can read.",
      },
      {
        title: "What the server stores",
        points: [
          "Your email address. If you sign in with a password, that password only as a hash (argon2id). If you sign in with Google, the identifier of your Google account, and no password.",
          "For each device: whether it is a phone, a browser, a Mac or a Windows PC, its name (such as “Chrome on macOS”), when it was linked, when it was last active, its public key and, on phones, an identifier of that installation.",
          "For each text: when it was sent or received, whether it came in or went out, whether it was read, its delivery status, its size, and an identifier that groups a conversation without telling with whom. The content is encrypted.",
          "Contacts and attachments, encrypted. We can see how many there are and their size.",
          "For each request a linked device makes to your phone: whether it is to send, to mark as read or to delete, when it was made, by which device, and how it ended. Its content is encrypted.",
          "For each linked device: copies of your key, each locked so that only that device can open it.",
          "Sign-in sessions, only as hashes.",
        ],
      },
      {
        title: "Logs and addresses on the network",
        text: "The server's logs hold identifiers, counts, statuses and durations, never content, numbers, emails or keys. Your IP address is kept in memory for a short time, to limit how often an address can try to sign in or link a device. It is not written to the database.",
      },
      {
        title: "Google",
        text: "If you choose to sign in with Google, Google confirms to our server who you are. From what it sends, we keep only your email address and the identifier of your account.",
      },
      {
        title: "In your browser",
        text: "The web app keeps your texts encrypted in this browser, with a key that scripts can use but not copy. Unlinking deletes them. It remembers your choice of language and theme. There are no cookies, no analytics and nothing loaded from other companies.",
      },
      {
        title: "On your Mac",
        text: "The Mac app keeps your key in the Keychain and your texts encrypted on disk. Times, identifiers and which texts were read are not encrypted there. It asks our server every hour whether there is a new version.",
      },
      {
        title: "On your Windows PC",
        text: "The Windows app keeps your key protected by your Windows account (DPAPI) and your texts encrypted on disk. Times, identifiers and which texts were read are not encrypted there. It asks our server every hour whether there is a new version.",
      },
      {
        title: "A limit you should know",
        text: "The web app itself is served by us. Encryption protects your texts from someone who reads our database, but you trust us to serve you the right code each time you open the page.",
      },
      {
        title: "Deleting",
        points: [
          "A text you delete on the phone is deleted from the server. An empty mark with its identifier stays, so that your other devices delete it too.",
          "Unlinking a device ends its access at once, and your phone makes a new key for what comes next.",
          "Deleting your account, in the Android app, deletes everything above from the server's database. The texts on your phone stay there.",
        ],
      },
    ],
  },
  terms: {
    title: "Terms of use",
    description: "What lintumi does, and what it depends on.",
    draftNote:
      "This is a draft, not an agreement in force. It describes how the service works today. Still missing: who provides the service, the law that applies, liability, and a legal review.",
    sections: [
      {
        title: "What lintumi is",
        text: "An SMS app for Android that you can also use from a browser, a Mac or a Windows PC. Your phone sends and receives every text, with your number and your plan. What your carrier charges for a text applies as usual.",
      },
      {
        title: "Your account and devices",
        points: [
          "An account is created on the Android app, with an email and a password or with Google, and keeps the way to sign in that it was created with. It has one active phone and up to 20 linked devices.",
          "A linked device can read your texts and send from your phone. Only link devices that are yours, and unlink the ones you no longer use.",
          "We cannot recover your texts or your key. If you lose a device, link another one and your phone sends the texts again.",
        ],
      },
      {
        title: "What it depends on",
        points: [
          "Your phone has to be on and online. A text you write on another device waits for up to 24 hours, then expires without being sent.",
          "“Delivered” is what your carrier reports, and not every carrier does.",
          "If your phone stops halfway through sending, lintumi tells you it does not know whether the text went out, and does not send it again by itself.",
          "lintumi works with SMS and MMS, not with RCS.",
        ],
      },
      {
        title: "The software",
        text: "lintumi is free software under the GNU Affero General Public License, version 3. As the license says, it comes without warranty.",
      },
      {
        title: "Leaving",
        text: "You can delete your account in the Android app at any time. That deletes your data from the server's database. The texts on your phone stay there.",
      },
    ],
  },
};
