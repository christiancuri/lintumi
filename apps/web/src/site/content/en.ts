/** English, and the shape of the other language: a missing key fails the types. */
export const en = {
  lang: "en",
  /** Start of every address in this language. */
  base: "",
  otherLanguage: { lang: "pt-BR", name: "Português", base: "/pt-br" },
  meta: {
    title: "lintumi: your phone's texts, on your computer",
    description:
      "An SMS app for Android. Read, reply and copy codes from any browser, a Mac or a Windows PC, encrypted end to end.",
  },
  nav: {
    codes: "Codes",
    privacy: "Privacy",
    download: "Download",
    openApp: "Open web app",
  },
  hero: {
    title: "Your phone’s texts, on your computer",
    text: "lintumi is an SMS app for Android. Read, reply and copy codes from any browser, a Mac or a Windows PC, with the phone still in your pocket.",
  },
  android: {
    apk: { top: "APK, not on Google Play yet", main: "Download for Android" },
    test: { top: "On Google Play", main: "Join the Android test" },
    playTop: "Get it on",
    playLabel: "Get it on Google Play",
    trademark:
      "Google Play and the Google Play logo are trademarks of Google LLC.",
  },
  computers: { mac: "Download for Mac", windows: "Download for Windows" },
  mock: {
    messages: "Messages",
    search: "Search people and texts",
    filters: ["All", "Unread", "People", "Codes"],
    codeFrom: "Banco Aurora, just now",
    copy: "Copy",
    newText: "New text",
    where: "lintumi.com, on your computer",
    placeholder: "Text Marina",
    chat: [
      {
        mine: false,
        text: "Mine. I found the recipe your mother used to make",
      },
      { mine: false, text: "Can you bring the good olive oil?" },
      { mine: true, text: "Already in the bag" },
      { mine: true, text: "Is 7 ok? I leave work at 6" },
      { mine: false, text: "Perfect, see you at 7 then" },
    ],
    dad: "Dad",
    weekday: "Wed",
    last: {
      marina: "Perfect, see you at 7 then",
      bank: "482 913 is your access code",
      dad: "Did you book the tickets?",
      pixwave: "Use 7305 to sign in",
      tomas: "You: I will send it tonight",
      parcel: "Your parcel arrives today, 2 to 6 pm",
      unknown: "Hi, is the bike still available?",
      clinic: "Appointment Monday at 9:30. Reply YES",
    },
  },
  codes: {
    title: "The code shows up where you type it",
    text: "When a bank or a site texts you a code, a small card appears on your Mac or Windows PC. Click once to copy it. The clipboard clears itself 90 seconds later.",
    enter: "Enter your access code",
    from: "Banco Aurora, to SIM 1",
    copy: "Copy Code",
  },
  steps: {
    title: "Ready in three steps",
    install: {
      title: "Install it on your Android",
      released: "Get lintumi on Google Play and choose it as your SMS app.",
      test: "Join the test on Google Play, install lintumi and choose it as your SMS app.",
      apk: "Download the APK from GitHub, install it and choose lintumi as your SMS app. It is not on Google Play yet, so Android asks you to allow the install.",
    },
    open: {
      title: "Open it on your computer",
      text: "Go to lintumi.com in any browser, or install the app. On a Mac it needs macOS 26 and Apple silicon; on a PC, 64-bit Windows 10 (version 1809) or later.",
    },
    scan: {
      title: "Scan the QR code",
      text: "Point your phone at the screen. Your conversations appear.",
    },
  },
  privacy: {
    title: "Only your devices can read them",
    encrypted: {
      title: "Encrypted end to end",
      text: "Texts are locked on your phone and opened on the devices you link. The key never reaches our server.",
    },
    unlink: {
      title: "Unlink from the phone",
      text: "See every linked browser and computer in one list, and remove any of them.",
    },
    server: {
      title: "What the server does see",
      text: "When a text moved, its size and which of your devices it was for. Never the words or the number.",
    },
  },
  source: {
    title: "Open source, all of it",
    text: "The apps for Android, Mac and Windows, the web app and the server are on GitHub, under the AGPL license. Read how your texts are encrypted, report a problem or run your own server.",
    button: "See the code on GitHub",
  },
  questions: {
    title: "Good to know",
    list: [
      {
        question: "Does my phone need to be on?",
        answer:
          "Yes. Texts are sent and received by your phone, so it has to be on and online. What you write while it is off goes out when it is back, for up to a day.",
      },
      {
        question: "Does it work with RCS chats?",
        answer:
          "No. lintumi handles SMS and MMS. Turn RCS off in Google Messages before you switch, so no message gets lost.",
      },
      {
        question: "Can I use both SIMs?",
        answer:
          "Yes. Pick the SIM for each text, on the phone or on the computer.",
      },
      {
        question: "Why does Windows warn me about the installer?",
        answer:
          "lintumi is new, and Windows warns about apps that few people have installed. Choose “More info” and check that the publisher is Copera LLC, who signs lintumi. Then choose “Run anyway”.",
      },
      {
        question: "Is there an iPhone app?",
        answer: "No. iOS does not let other apps read or send your texts.",
      },
    ],
  },
  end: { title: "Leave the phone where it is" },
  footer: {
    madeBy: "Made by",
    privacy: "Privacy",
    terms: "Terms",
    deleteAccount: "Delete account",
    source: "Open source on GitHub",
  },
  legal: { home: "Back to lintumi" },
};

export type SiteContent = typeof en;
