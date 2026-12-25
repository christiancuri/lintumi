/**
 * In force. They say what the code does and nothing else: check them against
 * apps/api/src/infra/db.ts and the sync code of the Android app whenever those
 * change, and move the date. Links are written as [label](address).
 */

export interface LegalPage {
  title: string;
  description: string;
  /** Who is responsible, and since when it is in force. */
  note: string;
  sections: {
    title: string;
    text?: string;
    /** A numbered list. */
    steps?: string[];
    points?: string[];
  }[];
}

export interface LegalPages {
  privacy: LegalPage;
  terms: LegalPage;
  deleteAccount: LegalPage;
}

export const legalEn: LegalPages = {
  privacy: {
    title: "Privacy policy",
    description:
      "What lintumi reads on your phone, what its server stores, and what it cannot see.",
    note: "In force since 25 December 2026. Firebolt Solutions provides lintumi and is responsible for your data (the “controller”, in the words of the law). Write to us at [contato@firebolt.solutions](mailto:contato@firebolt.solutions).",
    sections: [
      {
        title: "In short",
        points: [
          "lintumi is an SMS app. On its own, it works without an account and sends us nothing.",
          "Your texts leave the phone only after you agree to it on a screen in the app and link a device. They leave encrypted, and we do not have the key.",
          "We do not sell data. There are no ads and no analytics, in the apps or on this site.",
        ],
      },
      {
        title: "What the Android app reads on your phone",
        points: [
          "SMS and MMS: to show, receive, send and delete your texts, which is the job of an SMS app.",
          "Contacts: to show who each text is from and to let you pick whom to write to. Photos of contacts are shown on the phone and never sent.",
          "Your phone number and SIM cards: the carrier and the number of each one, to leave you out of the list of people in a group text, to show which SIM a text came to, and to let you choose which SIM sends.",
          "Camera: to read the QR code that links a device. The image is read on the phone and is not kept or sent.",
        ],
      },
      {
        title: "When something leaves your phone",
        text: "Creating an account sends us what an account needs, listed below, and no text. Texts start to go up only when you have agreed to it and at least one device is linked. Then the phone sends the texts of the period you chose in the settings (from 30 days to a year), their attachments, the names of the contacts in those conversations and, for each of your SIM cards, the carrier, the number and the name you give it. All of it goes encrypted, for your linked devices to show. It never sends the rest of your contact list.",
      },
      {
        title: "What we cannot see",
        text: "Your phone encrypts the words of your texts, the phone numbers, the names of contacts, the carrier, number and name of your SIM cards, and the files before they leave it. The key goes from the phone to each device you link through a QR code. It is never sent to our server in a form the server can read.",
      },
      {
        title: "What the server can read",
        points: [
          "Your email address. If you sign in with a password, that password only as a hash (argon2id). If you sign in with Google, the identifier of your Google account, and no password.",
          "For each device: whether it is a phone, a browser, a Mac or a Windows PC, its name (such as “Chrome on macOS”, or the brand and model of the phone), when it was linked, when it was last active, its public key and, on phones, an identifier of that installation.",
          "For each text: when it was sent or received, whether it came in or went out, whether it was read, its delivery status, its size, and an identifier that groups a conversation without telling with whom. The content is encrypted.",
          "Contacts and attachments, encrypted. We can see how many there are, their size, and which text an attachment belongs to.",
          "SIM cards, encrypted. We can see only how many SIM records there are and their size.",
          "For each request a linked device makes to your phone: whether it is to send, to mark as read or to delete, when it was made, by which device, and how it ended. Its content is encrypted.",
          "For each linked device: copies of your key, each locked so that only that device can open it.",
          "Sign-in sessions, only as hashes.",
        ],
      },
      {
        title: "Logs and addresses on the network",
        text: "Each part of the server keeps at most 3 log files of 10 MB, and the newest lines push out the oldest. The lines hold identifiers, counts, statuses and durations, never the content of texts, phone numbers, emails or keys. When one part of the server does not answer, the line about that error can hold the IP address and the browser of the request. Your IP address, and the email someone tries to sign in with, are also kept in memory for a short time, to limit repeated attempts. The IP address is not written to the database.",
      },
      {
        title: "Why we use it, and the legal basis",
        text: "These are the bases in the Brazilian data protection law (LGPD). The European one (GDPR) has the same three.",
        points: [
          "To give you the service you asked for (contract): your account, your devices, and passing encrypted texts between them.",
          "Because you agreed (consent): sending your texts, attachments, contact names, and the carrier, number and name of your SIM cards, encrypted, from the phone to the server. You can change your mind at any time.",
          "To keep the service safe (legitimate interest): limits on attempts, and logs to find errors and abuse.",
        ],
      },
      {
        title: "Who processes data for us",
        points: [
          "Contabo GmbH, a company in Germany: the server that runs lintumi.",
          "MongoDB Atlas, on Amazon Web Services: the database, with everything listed under “What the server can read”.",
          "Cloudflare: the network in front of the server. Every connection goes through it, so it sees your IP address and what the server receives, including your email and password when you sign in. The content of your texts is already encrypted by then, and Cloudflare has no key either.",
          "Google, only if you choose to sign in with it: it confirms to our server who you are. From what it sends, we keep only your email address and the identifier of your account.",
        ],
      },
      // Firebase: this section can go on its own, nothing else mentions it.
      {
        title: "Waking your phone",
        text: "When a linked device asks for something, Google’s Firebase Cloud Messaging wakes your phone. The message it carries is empty: it says neither who nor what. For this, Google handles a token that identifies the installation of the app, and our server keeps that token with your phone’s entry until you sign out or delete the account.",
      },
      {
        title: "Nobody else",
        text: "We give your data to no one else, unless the law obliges us to. Even then, we do not have the key to your texts.",
      },
      {
        title: "Data in other countries",
        text: "The server is with a provider in Germany, and the database is in the United States (Virginia). Cloudflare and Google work in several countries. So if you are in Brazil, or anywhere else outside those countries, your data is transferred abroad. lintumi cannot work without this transfer. What is in your texts goes encrypted wherever it goes.",
      },
      {
        title: "How long we keep it, and how it is deleted",
        points: [
          "Account and devices: until you delete the account. A device you unlink is removed at once.",
          "Texts and contact names: until you delete the text, or it gets older than the period you chose on the phone. The next time the phone syncs, the encrypted copy is deleted from the server. An empty mark with its identifier stays until you delete the account, so that your other devices delete it too.",
          "SIM cards: until you delete the account. The encrypted record stays after you take a SIM out, so that old texts still say which one they came to.",
          "With no linked device, or with sync turned off, the phone does not talk to the server about your texts. The encrypted copy that was already there stays, even if you delete the text on the phone, until sync is back or you delete the account.",
          "Attachments: deleted from the server with their text. A file sent from a linked device is there only for the phone to fetch, and is deleted within 7 days.",
          "Requests from linked devices: deleted within 7 days after they finish or expire.",
          "Sign-in sessions: 60 days without use. Attempts to link a device: 5 minutes.",
          "Logs: until newer lines push them out, as described above.",
          "Signing out or uninstalling the app does not delete the account. [Deleting the account](/delete-account) deletes everything the server’s database has about you. The texts on your phone stay there.",
        ],
      },
      {
        title: "Your rights",
        text: "The LGPD, the GDPR and similar laws let you:",
        points: [
          "know whether we have data about you, get a copy, and take it elsewhere;",
          "correct what is wrong;",
          "delete it, or ask us to block or stop a use you do not agree with;",
          "know who we share it with;",
          "take back your consent. Unlink your devices in the Android app and no more texts go up; delete the account to remove what is already there.",
        ],
      },
      {
        title: "How to use them",
        text: "Write to [contato@firebolt.solutions](mailto:contato@firebolt.solutions) from the email address of your account. We answer within 15 days, at no cost. We cannot open your texts, so a copy of them can only come from your phone. If our answer does not solve it, you can complain to the data protection authority: in Brazil, the ANPD; in Europe, the one of your country.",
      },
      {
        title: "Security",
        text: "Beyond the encryption of your texts, connections use HTTPS, and passwords and sessions are stored only as hashes. No system is free of failures. If an incident puts your data at risk, we will tell you and the authorities as the law requires.",
      },
      {
        title: "A limit you should know",
        text: "The web app itself is served by us. Encryption protects your texts from someone who reads our database, but you trust us to serve you the right code each time you open the page.",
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
        title: "Children and teenagers",
        text: "lintumi is not for people under 18. If you learn that someone under 18 has an account, write to us and we will delete it.",
      },
      {
        title: "Changes to this policy",
        text: "When it changes, the new text and its date appear here. If the change affects what we do with your data, we will tell you before it applies, and ask again where your consent is needed.",
      },
    ],
  },
  terms: {
    title: "Terms of use",
    description: "What lintumi does, what it depends on, and the rules.",
    note: "In force since 25 December 2026. Firebolt Solutions provides lintumi. Write to us at [contato@firebolt.solutions](mailto:contato@firebolt.solutions). By creating an account, you agree to these terms.",
    sections: [
      {
        title: "What lintumi is",
        text: "An SMS app for Android that you can also use from a browser, a Mac or a Windows PC. Your phone sends and receives every text, with your number and your plan. lintumi is free. What your carrier charges for a text applies as usual.",
      },
      {
        title: "Your account and devices",
        points: [
          "You must be 18 or older.",
          "An account is created on the Android app, with an email and a password or with Google, and keeps the way to sign in that it was created with. It has one active phone and up to 20 linked devices.",
          "A linked device can read your texts and send from your phone. Only link devices that are yours, and unlink the ones you no longer use.",
          "Keep your password to yourself. We cannot recover it, your texts or your key. If you lose a device, link another one and your phone sends the texts again.",
        ],
      },
      {
        title: "What you may not do",
        points: [
          "Send spam, fraud, threats or anything else the law forbids.",
          "Use lintumi to read or send someone else’s texts without their permission.",
          "Attack or overload the server, or try to get into accounts that are not yours.",
        ],
      },
      {
        title: "What it depends on",
        points: [
          "Your phone has to be on and online. A text you write on another device waits for up to 24 hours, then expires without being sent.",
          "“Delivered” is what your carrier reports, and not every carrier does.",
          "If your phone stops halfway through sending, lintumi tells you it does not know whether the text went out, and does not send it again by itself.",
          "lintumi works with SMS and MMS, not with RCS.",
          "Do not count on a linked device in an emergency. Use the phone.",
        ],
      },
      {
        title: "Your texts and your data",
        text: "Your texts are yours. The [privacy policy](/privacy) says what we store and what we cannot see.",
      },
      {
        title: "The software",
        text: "The apps and the server are free software under the GNU Affero General Public License, version 3. That license covers what you do with the code. These terms cover the service we run at lintumi.com.",
      },
      {
        title: "No warranty",
        text: "We work to keep lintumi running, but we do not promise that it will never stop or fail, or that every text will arrive. As far as the law allows, the service is provided as it is.",
      },
      {
        title: "Our liability",
        text: "As far as the law allows, we are not liable for indirect losses, or for what is outside our control, such as failures of your carrier, your phone or your connection. This does not limit our liability for harm we cause on purpose or by gross negligence, or in any case where the law does not allow a limit.",
      },
      {
        title: "Leaving",
        points: [
          "You can stop at any time and [delete your account](/delete-account). The texts on your phone stay there.",
          "We may suspend or close an account that breaks these terms or puts the service or other people at risk. We will tell you why, unless the law forbids it, and you can answer by email.",
          "If we end the service, we will announce it on this site beforehand. Your texts stay on your phone.",
        ],
      },
      {
        title: "Changes to these terms",
        text: "When they change, the new text and its date appear here. If the change matters to you, we will tell you before it applies. If you do not agree, you can delete your account.",
      },
      {
        title: "The law that applies",
        text: "Brazilian law. If you are a consumer, you keep every right that the law gives you, including the Brazilian Consumer Defense Code, and you can go to the courts of the place where you live. Nothing in these terms takes that away.",
      },
    ],
  },
  deleteAccount: {
    title: "Delete your account",
    description:
      "How to delete your lintumi account and its data, in the Android app or by email.",
    note: "This page is about lintumi, the SMS app for Android developed by Firebolt Solutions, and the account you use with it.",
    sections: [
      {
        title: "In the Android app",
        steps: [
          "Open lintumi on your phone and tap the “Settings” button at the top of the list of conversations.",
          "Under “Account”, tap “Delete account”.",
          "If you sign in with a password, enter it.",
          "Tap “Delete account” to confirm. If you sign in with Google, choose your Google account next.",
        ],
        text: "The account is deleted right away. This cannot be undone.",
      },
      {
        title: "Without the app, or without the password",
        steps: [
          "Write to [contato@firebolt.solutions](mailto:contato@firebolt.solutions) from the email address of your account.",
          "Say that you want to delete your lintumi account. Do not send your password.",
          "We may reply to that address to make sure that it was you who asked.",
        ],
        text: "We delete the account and answer within 15 days.",
      },
      {
        title: "What is deleted",
        points: [
          "Your email address, and the hash of your password or the identifier of your Google account.",
          "Your phone and all linked devices, with their sessions and locked copies of your key. They all lose access.",
          "The encrypted copies of your texts, attachments, contact names and SIM card details, and the requests made by linked devices.",
        ],
      },
      {
        title: "What is kept",
        points: [
          "On our server, only the logs: at most 3 files of 10 MB for each part of the server, where new lines push out the oldest. They have no content of texts, phone numbers or emails; a line about an error can have an IP address.",
          "On your phone, your texts. They belong to the phone, not to the account.",
        ],
      },
      {
        title: "Without deleting the account",
        text: "A text you delete on the phone is also deleted from the server, with its attachments. You can unlink any device in the app. The [privacy policy](/privacy) has the details.",
      },
    ],
  },
};
