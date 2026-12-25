/**
 * A phone without a phone, for development. With `pnpm dev` running:
 *
 *   pnpm -F @lintumi/web phone [--pt] [--api http://localhost:3100]
 *
 * It makes a test account with invented texts. To link a browser, open
 * http://localhost:5180/app, copy the QR code's text in the console with
 *   copy(document.querySelector("[data-link]").dataset.link)
 * and paste it here. The account is deleted on Ctrl+C.
 */

import { createInterface } from "node:readline/promises";
import { parseArgs } from "node:util";

import { MARINA, fakeConversations, fakeSims } from "./phone/conversations.ts";
import { FakePhone } from "./phone/fake-phone.ts";
import type { Answer } from "./phone/fake-phone.ts";

const { values } = parseArgs({
  options: {
    api: { type: "string", default: "http://localhost:3100" },
    pt: { type: "boolean", default: false },
  },
});

const ANSWERS: Answer[] = [
  "deliver",
  "fail",
  "missing",
  "uncertain",
  "expire",
  "hold",
];
const HELP = `Paste the text of a QR code to link a browser, or type:
  text <words>     Marina sends you a text
  offline, online  the phone's connection
  rotate           a new key for the linked devices
  ${ANSWERS.join(", ")}  what happens to texts from now on`;

const phone = new FakePhone(values.api);
await phone.register();
const language = values.pt ? "pt" : "en";
await phone.putSims(fakeSims(language));
await phone.addConversations(fakeConversations(language));
phone.connect();
console.log(HELP);

const terminal = createInterface({
  input: process.stdin,
  output: process.stdout,
});
terminal.on("SIGINT", () => terminal.close());

async function run(line: string): Promise<string> {
  const answer = ANSWERS.find((name) => name === line);
  if (answer) {
    phone.answer = answer;
    await phone.work();
  } else if (line.startsWith("lintumi://")) await phone.approve(line);
  else if (line.startsWith("text ")) await phone.receive(MARINA, line.slice(5));
  else if (line === "offline") phone.disconnect();
  else if (line === "online") phone.connect();
  else if (line === "rotate") await phone.rotate();
  else return HELP;
  return "Done";
}

for await (const line of terminal) {
  const result = await run(line.trim()).catch((error: unknown) =>
    error instanceof Error ? error.message : "Failed",
  );
  console.log(result);
}
await phone.deleteAccount();
