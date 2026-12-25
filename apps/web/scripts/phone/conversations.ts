import type { SimPayload } from "@lintumi/common";

/** Invented people and texts, with numbers that belong to nobody. */

export type Language = "en" | "pt";

export interface FakeText {
  mine: boolean;
  body: string;
  /** Null for the same minute as the one before. */
  minutesAgo: number;
  read?: boolean;
  from?: string;
}

export interface FakeConversation {
  addresses: string[];
  names: string[];
  sim: 1 | 2 | null;
  texts: FakeText[];
}

/** The lines of the phone, the first slot first. */
export function fakeSims(language: Language): SimPayload[] {
  return [
    {
      slot: 1,
      label: null,
      carrier: "Claro",
      number: "+551155551234",
      color: "blue",
    },
    {
      slot: 2,
      label: language === "pt" ? "Trabalho" : "Work",
      carrier: "Claro",
      number: "+15555550167",
      color: "violet",
    },
  ];
}

export const MARINA = "+551155500118";
const DAY = 24 * 60;

type Line = [who: "me" | "them", en: string, pt: string];

function conversation(
  language: Language,
  address: string,
  name: { en: string; pt: string } | null,
  minutesAgo: number,
  lines: Line[],
  { unread = 0, sim = 1 }: { unread?: number; sim?: 1 | 2 | null } = {},
): FakeConversation {
  return {
    addresses: [address],
    names: name ? [name[language]] : [],
    sim,
    texts: lines.map(([who, en, pt], index) => ({
      mine: who === "me",
      body: language === "pt" ? pt : en,
      minutesAgo: minutesAgo + (lines.length - 1 - index),
      read: index < lines.length - unread,
    })),
  };
}

const same = (name: string) => ({ en: name, pt: name });

export function fakeConversations(language: Language): FakeConversation[] {
  const group = {
    addresses: [MARINA, "+552155500177"],
    names: ["Marina Sales", "Tomás Rey"],
    sim: 2 as const,
    texts: [
      {
        mine: false,
        from: "+552155500177",
        body:
          language === "pt" ? "Quem leva o bolo?" : "Who is bringing the cake?",
        minutesAgo: 4 * DAY + 2,
        read: true,
      },
      {
        mine: false,
        from: MARINA,
        body: language === "pt" ? "Eu levo!" : "I am!",
        minutesAgo: 4 * DAY,
        read: true,
      },
    ],
  };
  return [
    conversation(
      language,
      MARINA,
      same("Marina Sales"),
      1,
      [
        [
          "them",
          "Dinner tonight? Just us, nothing fancy",
          "Jantar hoje? Só a gente, nada demais",
        ],
        ["me", "Yes! Your place or mine?", "Sim! Na sua casa ou na minha?"],
        [
          "them",
          "Mine. I found the recipe your mother used to make",
          "Na minha. Achei a receita que a sua mãe fazia",
        ],
        [
          "them",
          "Can you bring the good olive oil?",
          "Você traz aquele azeite bom?",
        ],
        ["me", "Already in the bag", "Já está na sacola"],
        [
          "me",
          "Is 7 ok? I leave work at 6",
          "Pode ser às 7? Saio do trabalho às 6",
        ],
        ["them", "Perfect, see you at 7 then", "Perfeito, até as 7 então"],
      ],
      { unread: 2 },
    ),
    conversation(
      language,
      "BancoAurora",
      same("Banco Aurora"),
      5,
      [
        [
          "them",
          "Banco Aurora: purchase of R$ 64,90 approved at Padaria Central.",
          "Banco Aurora: compra de R$ 64,90 aprovada na Padaria Central.",
        ],
        [
          "them",
          "Banco Aurora: 482 913 is your access code. We never call to ask for it.",
          "Banco Aurora: 482 913 é o seu código de acesso. Nunca ligamos para pedir.",
        ],
      ],
      { unread: 1 },
    ),
    conversation(language, "+551155500103", { en: "Dad", pt: "Pai" }, 83, [
      ["me", "Which weekend works for you?", "Qual fim de semana é bom?"],
      [
        "them",
        "The 16th. Did you book the tickets?",
        "O do dia 16. Você comprou as passagens?",
      ],
    ]),
    conversation(language, "Pixwave", null, 170, [
      [
        "them",
        "Use code 7305 to sign in to Pixwave.",
        "Pixwave: use o código 7305 para entrar.",
      ],
    ]),
    conversation(
      language,
      "+552155500177",
      same("Tomás Rey"),
      270,
      [
        [
          "them",
          "Can you send me the floor plan?",
          "Você me manda a planta do apartamento?",
        ],
        ["me", "I will send it tonight", "Mando hoje à noite"],
      ],
      { sim: 2 },
    ),
    conversation(
      language,
      "5552",
      same("Correio Express"),
      320,
      [
        [
          "them",
          "Your parcel arrives today, 2 to 6 pm",
          "Sua encomenda chega hoje, das 14h às 18h",
        ],
      ],
      { sim: null },
    ),
    conversation(language, "+551155500142", null, 2 * DAY, [
      [
        "them",
        "Hi, is the bike still available?",
        "Oi, a bicicleta ainda está à venda?",
      ],
    ]),
    conversation(language, "5559", same("Clínica Horizonte"), 2 * DAY + 60, [
      [
        "them",
        "Appointment Monday at 9:30. Reply YES to confirm",
        "Consulta segunda às 9h30. Responda SIM para confirmar",
      ],
    ]),
    group,
  ];
}
