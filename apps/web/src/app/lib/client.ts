import { currentBundle, setBundle } from "./bundle.ts";
import { wipe } from "./db.ts";
import { NetworkError } from "./http.ts";
import { showAll, showOutbox, showRecords } from "./records.ts";
import {
  UnlinkedError,
  authorized,
  setSession,
  whenUnlinked,
} from "./session.ts";
import { resetClient, useClient } from "./store.ts";
import { startSync, tellStatus } from "./sync.ts";
import { listenToTabs, tellTabs } from "./tabs.ts";
import { loadBundle, loadSession } from "./vault.ts";

let running: AbortController | null = null;

function isSupported(): boolean {
  return (
    globalThis.isSecureContext &&
    "indexedDB" in globalThis &&
    "locks" in navigator &&
    "subtle" in crypto
  );
}

function stop(notice: "unlinked" | null): void {
  running?.abort();
  running = null;
  setSession(null);
  setBundle(null);
  resetClient("none", notice);
}

/** Opens what this browser has, or the linking screen when it has nothing. */
export async function openClient(): Promise<void> {
  running?.abort();
  running = new AbortController();
  const { signal } = running;
  const [session, bundle] = await Promise.all([loadSession(), loadBundle()]);
  if (!session || !bundle) {
    stop(useClient.getState().notice);
    return;
  }
  setSession(session);
  setBundle(bundle);
  resetClient("linked");
  tellTabs({ type: "hello" });
  await showAll(bundle);
  if (!signal.aborted) startSync(signal);
}

async function forget(notice: "unlinked" | null): Promise<void> {
  running?.abort();
  // Before the linking screen is back: it makes a new device key.
  await wipe();
  stop(notice);
  tellTabs({ type: "unlinked" });
}

/** Unlinks this browser. Throws `NetworkError` when the server is not told. */
export async function unlinkThisBrowser(): Promise<void> {
  try {
    await authorized("/auth/logout", { method: "POST" });
  } catch (error) {
    // Already unlinked: `whenUnlinked` cleans up.
    if (error instanceof UnlinkedError) return;
    throw new NetworkError();
  }
  await forget(null);
}

export async function startClient(): Promise<void> {
  if (!isSupported()) {
    resetClient("unsupported");
    return;
  }
  whenUnlinked(() => void forget("unlinked"));
  listenToTabs((message) => {
    if (message.type === "linked") {
      void openClient();
      return;
    }
    if (useClient.getState().link !== "linked") return;
    switch (message.type) {
      case "records":
        void showRecords(currentBundle(), message.ids);
        break;
      case "outbox":
        void showOutbox(currentBundle());
        break;
      case "keys":
        void loadBundle().then(async (bundle) => {
          if (!bundle) return;
          setBundle(bundle);
          await showAll(bundle);
        });
        break;
      case "hello":
        tellStatus();
        break;
      case "status": {
        const { type: _, ...status } = message;
        useClient.setState(status);
        break;
      }
      case "unlinked":
        stop("unlinked");
        break;
    }
  });
  try {
    await openClient();
  } catch {
    // Private windows of some browsers refuse to store keys.
    resetClient("unsupported");
  }
}
