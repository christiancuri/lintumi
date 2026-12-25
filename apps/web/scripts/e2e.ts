/**
 * End-to-end check: the built app in a headless Chrome, a real API and a fake
 * phone. `pnpm build` first; needs Chrome and the Mongo container.
 */

import assert from "node:assert/strict";

import {
  WEB_URL,
  API_URL,
  link,
  openPage,
  readQr,
  startStack,
} from "./e2e/stack.ts";
import { MARINA, fakeConversations, fakeSims } from "./phone/conversations.ts";
import { FakePhone } from "./phone/fake-phone.ts";

const PNG = Uint8Array.from(
  Buffer.from(
    "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkaPhfDwADgwGAoMzK3wAAAABJRU5ErkJggg==",
    "base64",
  ),
);

let steps = 0;
async function step(name: string, check: () => Promise<void>): Promise<void> {
  await check();
  steps++;
  console.log(`ok  ${name}`);
}

/** Polls what the phone knows: the browser cannot tell when it is done. */
async function eventually(check: () => boolean, what: string): Promise<void> {
  for (let attempt = 0; attempt < 100; attempt++) {
    if (check()) return;
    await new Promise((resolve) => setTimeout(resolve, 50));
  }
  assert.fail(what);
}

const { browser, stop } = await startStack();
const phone = new FakePhone(API_URL);
let registered = false;
try {
  await phone.register();
  registered = true;
  const conversations = fakeConversations("en");
  await phone.putSims(fakeSims("en"));
  await phone.addConversations(conversations);
  phone.connect();
  const { page, problems } = await openPage(browser, {
    viewport: { width: 1440, height: 900 },
    permissions: ["clipboard-read", "clipboard-write"],
  });
  page.setDefaultTimeout(10_000);
  const field = page.getByLabel("Message", { exact: true });
  const texts = page.getByRole("list", { name: "Texts" });
  const bubble = (text: string) =>
    texts.getByRole("listitem").filter({ hasText: text });
  const write = async (text: string) => {
    await field.fill(text);
    await field.press("Enter");
  };
  let deviceId = "";

  await step("links by the QR code and shows every conversation", async () => {
    deviceId = await link(page, phone);
    await page.getByText("Phone connected").waitFor();
    assert.equal(
      await page.locator("[data-row]").count(),
      conversations.length,
    );
  });

  await step("opens a conversation and marks it as read", async () => {
    assert.equal(phone.unreadIn(MARINA), 2);
    await page
      .locator("[data-row]")
      .filter({ hasText: "Marina Sales" })
      .first()
      .click();
    await bubble("Already in the bag").waitFor();
    await eventually(() => phone.unreadIn(MARINA) === 0, "still unread");
  });

  await step("shows a text as it arrives", async () => {
    await phone.receive(MARINA, "Bring a jacket too");
    await bubble("Bring a jacket too").waitFor();
  });

  await step("sends a text through the phone", async () => {
    await write("On my way");
    await bubble("On my way").getByText("Delivered").waitFor();
    assert.equal(await bubble("On my way").count(), 1);
    assert.equal(phone.sent.at(-1)?.body, "On my way");
    assert.deepEqual(phone.sent.at(-1)?.addresses, [MARINA]);
  });

  await step("waits for the phone, and can cancel", async () => {
    phone.answer = "hold";
    await write("Never mind this");
    const waiting = bubble("Never mind this");
    await waiting.getByText("Waiting for your phone").waitFor();
    await waiting.getByRole("button", { name: "Cancel" }).click();
    await waiting.waitFor({ state: "detached" });
    phone.answer = "deliver";
    await phone.work();
    assert.notEqual(phone.sent.at(-1)?.body, "Never mind this");
  });

  await step(
    "says when a text failed, expired or may have gone out",
    async () => {
      phone.answer = "fail";
      await write("This one fails");
      await bubble("This one fails")
        .getByText("Claro · 1234 could not send this text")
        .waitFor();
      phone.answer = "expire";
      await write("This one expires");
      await bubble("This one expires").getByText("offline for a day").waitFor();
      phone.answer = "uncertain";
      await write("This one is unclear");
      await bubble("This one is unclear")
        .getByText("may have gone out")
        .waitFor();
      phone.answer = "deliver";
      await bubble("This one fails")
        .getByRole("button", { name: "Send again" })
        .click();
      await bubble("This one fails").getByText("Delivered").waitFor();
      assert.equal(phone.sent.at(-1)?.body, "This one fails");
    },
  );

  await step("names the lines, and sends with the chosen one", async () => {
    const chip = page.getByRole("button", { name: /Press to change/ });
    assert.match((await chip.textContent()) ?? "", /Claro · 1234/);
    await chip.focus();
    await page.keyboard.press("Enter");
    const chosen = page.getByRole("menuitemradio", { checked: true });
    assert.match((await chosen.textContent()) ?? "", /\+55 11 5555-1234/);
    // The focus gets there a moment after the list.
    await page.locator("[role=menuitemradio]:focus").waitFor();
    await page.keyboard.press("ArrowDown");
    await page.keyboard.press("Enter");
    await chip.filter({ hasText: "Work · 0167" }).waitFor();
    await write("From my work number");
    // Right away: the choice holds while the first one is being locked.
    await write("And this one too");
    await bubble("And this one too").getByText("Delivered").waitFor();
    assert.deepEqual(
      phone.sent.slice(-2).map(({ sim }) => sim),
      [2, 2],
    );
    const sent = bubble("From my work number");
    await sent.getByText("Work · 0167").waitFor();
    await page
      .locator("[data-row]")
      .filter({ hasText: "Marina Sales" })
      .first()
      .getByRole("img", { name: "SIM: Work · 0167" })
      .waitFor();
  });

  await step("offers the other line when one is not there", async () => {
    phone.answer = "missing";
    await write("Through the other one");
    const failed = bubble("Through the other one");
    await failed
      .getByText("Not sent: Work · 0167 is no longer in the phone")
      .waitFor();
    phone.answer = "deliver";
    await failed
      .getByRole("button", { name: "Send with Claro · 1234" })
      .click();
    await failed.getByText("Delivered").waitFor();
    assert.equal(await failed.count(), 1);
    assert.equal(phone.sent.at(-1)?.sim, 1);
  });

  await step("sends and shows attachments", async () => {
    await page.locator("input[type=file]").setInputFiles({
      name: "dot.png",
      mimeType: "image/png",
      buffer: Buffer.from(PNG),
    });
    await write("A picture for you");
    await bubble("A picture for you").getByText("Delivered").waitFor();
    assert.deepEqual(phone.sent.at(-1)?.files, [PNG.length]);
    await phone.receive(MARINA, "And one for me", {
      name: "dot.png",
      mime: "image/png",
      bytes: PNG,
    });
    await bubble("And one for me").locator("img[src^=blob]").waitFor();
  });

  await step("copies a code from its card", async () => {
    await page
      .locator("[data-row]")
      .filter({ hasText: "Banco Aurora" })
      .first()
      .click();
    await page.getByText("to Claro · 1234").waitFor();
    await page.getByRole("button", { name: "Copy code" }).click();
    const copied = await page.evaluate(() => navigator.clipboard.readText());
    assert.equal(copied, "482913");
    await page.getByText("This sender does not take replies.").waitFor();
  });

  await step("writes to a new number", async () => {
    await page.getByRole("link", { name: "New text" }).click();
    await page.getByLabel("To", { exact: true }).fill("+55 11 5550-0199");
    await field.fill("Hello from the browser");
    await field.press("Enter");
    await bubble("Hello from the browser").getByText("Delivered").waitFor();
    assert.equal(
      phone.sent
        .at(-1)
        ?.addresses.join()
        .replace(/[^+\d]/g, ""),
      "+551155500199",
    );
  });

  await step("searches on this browser, by keyboard", async () => {
    await page.keyboard.press("ControlOrMeta+k");
    await page.keyboard.type("olive oil");
    await page.keyboard.press("Enter");
    await bubble("Can you bring the good olive oil?").waitFor();
    await page.keyboard.press("ControlOrMeta+k");
    await page.keyboard.press("Escape");
  });

  await step("deletes a text on the phone, after asking", async () => {
    const before = phone.countIn(MARINA);
    const target = bubble("Bring a jacket too");
    await target.hover();
    await target.getByRole("button", { name: "Text options" }).click();
    await page.getByRole("menuitem", { name: "Delete text" }).click();
    await page.getByRole("button", { name: "Delete", exact: true }).click();
    await target.waitFor({ state: "detached" });
    assert.equal(phone.countIn(MARINA), before - 1);
  });

  await step("reads texts under a new key", async () => {
    await phone.rotate();
    await phone.receive(MARINA, "Locked with the new key");
    await bubble("Locked with the new key").waitFor();
    await write("Answered with the new key");
    await bubble("Answered with the new key").getByText("Delivered").waitFor();
  });

  await step("has no CSP or console errors in normal use", async () => {
    assert.deepEqual(problems, []);
  });

  await step(
    "keeps a text until there is a network, and sends it once",
    async () => {
      const before = phone.sent.length;
      await page.context().setOffline(true);
      await write("Written without a network");
      const written = bubble("Written without a network");
      await written.getByText("Waiting for a connection").waitFor();
      await page.getByText("No connection to the server.").first().waitFor();
      // Only what this step breaks on purpose.
      problems.length = 0;
      await page.context().setOffline(false);
      await written.getByText("Delivered").waitFor();
      assert.equal(phone.sent.length, before + 1);
    },
  );

  await step("tries again when only the request failed", async () => {
    let failures = 0;
    await page.route("**/api/v1/commands", async (route) => {
      if (failures++ < 2) await route.abort();
      else await route.continue();
    });
    await write("Third time lucky");
    await bubble("Third time lucky").getByText("Delivered").waitFor();
    assert.equal(failures, 3);
    await page.unroute("**/api/v1/commands");
    problems.length = 0;
  });

  await step("survives a refresh whose answer got lost", async () => {
    let old: string | undefined;
    let refreshes = 0;
    await page.route("**/api/v1/**", async (route) => {
      const url = route.request().url();
      if (url.endsWith("/auth/refresh")) {
        // The server gets the first one, but its answer never arrives.
        const answer = await route.fetch();
        if (refreshes++ === 0) await route.abort();
        else await route.fulfill({ response: answer });
        return;
      }
      const token = await route.request().headerValue("authorization");
      old ??= token ?? undefined;
      if (token !== old) {
        await route.continue();
        return;
      }
      await route.fulfill({
        status: 401,
        json: { error: { code: "token_expired", message: "" } },
      });
    });
    await phone.receive(MARINA, "After a lost answer");
    await bubble("After a lost answer").waitFor({ timeout: 30_000 });
    assert.ok(refreshes >= 3, "no 409 on the way");
    await page.unroute("**/api/v1/**");
    problems.length = 0;
  });

  await step("refuses a key that is not the phone's", async () => {
    const forged = await phone.forgeKey(deviceId);
    await page.route("**/api/v1/keys/me", (route) =>
      route.fulfill({ json: forged }),
    );
    await page.reload();
    const warning = page.getByText("may not be from your phone").first();
    await warning.waitFor();
    await write("Still with the old key");
    await bubble("Still with the old key").getByText("Delivered").waitFor();
    await page.unroute("**/api/v1/keys/me");
    await page.reload();
    await bubble("Still with the old key").waitFor();
    await warning.waitFor({ state: "detached" });
  });

  await step("says when the phone is offline", async () => {
    phone.disconnect();
    await page.getByText("Phone offline").waitFor();
    // The banner gives the phone a minute to come back.
    const later = await page.context().newPage();
    await later.clock.install({ time: Date.now() + 120_000 });
    await later.goto(`${WEB_URL}/app`);
    await later.getByText("Your phone is offline.").first().waitFor();
    await later.close();
    phone.connect();
    await page.getByText("Phone connected").waitFor();
  });

  await step("keeps texts and keys locked at rest", async () => {
    const stored = await page.evaluate(async () => {
      const plain: string[] = [];
      let exportable = 0;
      const walk = (value: unknown): void => {
        if (value instanceof CryptoKey) {
          if (value.extractable && value.type !== "public") exportable++;
        } else if (value instanceof ArrayBuffer || ArrayBuffer.isView(value)) {
          plain.push(new TextDecoder().decode(value));
        } else if (typeof value === "string") plain.push(value);
        else if (value && typeof value === "object") {
          Object.values(value).forEach(walk);
        }
      };
      const read = <T>(request: IDBRequest<T>) =>
        new Promise<T>((resolve, reject) => {
          request.addEventListener("success", () => resolve(request.result));
          request.addEventListener("error", () => reject(request.error));
        });
      for (const { name } of await indexedDB.databases()) {
        const db = await read(indexedDB.open(name ?? ""));
        for (const store of db.objectStoreNames) {
          const all = db.transaction(store).objectStore(store);
          walk(await read(all.getAll()));
        }
        db.close();
      }
      walk(Object.entries(localStorage));
      return { text: plain.join("\n"), exportable };
    });
    assert.ok(stored.text.length > 1000);
    assert.equal(stored.exportable, 0);
    for (const secret of ["olive oil", "Marina", "5550", "Claro", "convKey"]) {
      assert.ok(!stored.text.includes(secret), `"${secret}" is readable`);
    }
  });

  await step("updates what 0.3.0 kept, and gets the SIMs", async () => {
    await page.route("**/api/v1/commands", (route) => route.abort());
    await write("Waiting through the update");
    const waiting = bubble("Waiting through the update");
    await waiting.getByText("Waiting for a connection").waitFor();
    await page.route("**/api/v1/sync/changes*", (route) => route.abort());
    const app = page.url();
    // A page without the app, to put back the database of 0.3.0: the same
    // records and reading position, and nothing about SIMs.
    await page.goto(`${WEB_URL}/robots.txt`);
    const before = await page.evaluate(async () => {
      const done = <T>(request: IDBRequest<T>) =>
        new Promise<T>((resolve, reject) => {
          request.addEventListener("success", () => resolve(request.result));
          request.addEventListener("error", () => reject(request.error));
        });
      const now = await done(indexedDB.open("lintumi"));
      const names = [...now.objectStoreNames].filter((name) => name !== "sims");
      const kept: {
        name: string;
        inline: boolean;
        keys: IDBValidKey[];
        values: unknown[];
      }[] = [];
      for (const name of names) {
        const store = now.transaction(name).objectStore(name);
        const inline = store.keyPath !== null;
        const [keys, values] = await Promise.all([
          done(store.getAllKeys()),
          done(store.getAll()),
        ]);
        kept.push({ name, inline, keys, values });
      }
      now.close();
      await done(indexedDB.deleteDatabase("lintumi"));
      const open = indexedDB.open("lintumi", 1);
      open.addEventListener("upgradeneeded", () => {
        for (const { name, inline, keys, values } of kept) {
          const store = open.result.createObjectStore(
            name,
            inline ? { keyPath: "id" } : undefined,
          );
          values.forEach((value, i) =>
            inline ? store.put(value) : store.put(value, keys[i]),
          );
        }
      });
      // Stays open, like a tab with the old version.
      await done(open);
      const sizes = kept.map(({ name, keys }) => [name, keys.length] as const);
      const state = kept.find(({ name }) => name === "state");
      return { sizes: Object.fromEntries(sizes), cursor: state?.values[0] };
    });
    assert.ok(Number(before.cursor) > 0, "no reading position");
    assert.equal(before.sizes["outbox"], 1);

    const updated = await page.context().newPage();
    let since: string | null = null;
    let reading = false;
    await updated.route("**/api/v1/commands", (route) =>
      reading ? route.continue() : route.abort(),
    );
    await updated.route("**/api/v1/sync/changes*", async (route) => {
      since ??= new URL(route.request().url()).searchParams.get("since");
      await (reading ? route.continue() : route.abort());
    });
    await updated.goto(app);
    await updated.getByText("Close the other lintumi tabs").waitFor();
    await page.goto("about:blank");
    // Everything is on the screen before the server has answered.
    const rows = updated.locator("[data-row]");
    await rows.filter({ hasText: "Banco Aurora" }).first().waitFor();
    const kept = updated
      .getByRole("list", { name: "Texts" })
      .getByRole("listitem")
      .filter({ hasText: "Waiting through the update" });
    await kept.waitFor();
    const count = await rows.count();
    assert.ok(count >= conversations.length);
    assert.equal(await updated.getByText("Claro · 1234").count(), 0);
    reading = true;
    await updated.getByRole("button", { name: /Send with Claro/ }).waitFor();
    await kept.getByText("Delivered").waitFor({ timeout: 30_000 });
    assert.equal(since, "0");
    assert.equal(await rows.count(), count);
    assert.equal(
      phone.sent.filter(({ body }) => body === "Waiting through the update")
        .length,
      1,
    );
    // Only once: the next time goes on from where it was.
    const next = updated.waitForRequest("**/api/v1/sync/changes*");
    await updated.reload();
    assert.ok(!(await next).url().endsWith("since=0"));
    await updated.close();
    await page.unroute("**/api/v1/commands");
    await page.unroute("**/api/v1/sync/changes*");
    await page.goto(app);
    await bubble("Waiting through the update").waitFor();
    problems.length = 0;
  });

  await step("opens again from this browser, and in a second tab", async () => {
    await page.reload();
    await bubble("Locked with the new key").waitFor();
    const second = await page.context().newPage();
    await second.goto(`${WEB_URL}/app`);
    await second.locator("[data-row]").first().waitFor();
    await phone.receive(MARINA, "To both tabs");
    await second.getByText("To both tabs").first().waitFor();
    await bubble("To both tabs").waitFor();
    await second.close();
  });

  await step("has nothing against the CSP and no third parties", async () => {
    assert.deepEqual(problems, []);
  });

  await step("forgets everything when the phone unlinks it", async () => {
    await phone.unlink(deviceId);
    await page.getByText("This browser was unlinked.").waitFor();
    await page.getByRole("img", { name: /QR/ }).waitFor();
    assert.equal(await page.getByText("Marina Sales").count(), 0);
  });

  await step("shows a new QR code when the answer got lost", async () => {
    let lost = 0;
    await page.route("**/claim", async (route) => {
      const answer = await route.fetch();
      if (answer.status() === 200 && lost++ === 0) await route.abort();
      else await route.fulfill({ response: answer });
    });
    const first = await readQr(page);
    const created = page.waitForResponse((response) =>
      response.url().endsWith("/pairings"),
    );
    await phone.approve(first);
    await created;
    await page.getByRole("img", { name: /QR/ }).waitFor();
    assert.notEqual(await readQr(page), first);
    assert.equal(lost, 1);
    await page.unroute("**/claim");
  });

  await step("links again", async () => {
    await link(page, phone);
    await page.getByText("Phone connected").waitFor();
  });
  console.log(`${steps} steps passed`);
} finally {
  if (registered) await phone.deleteAccount();
  await stop();
}
