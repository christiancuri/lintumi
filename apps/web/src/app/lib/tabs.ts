import type { PhoneEvent } from "@lintumi/common";

import type { RecordIds } from "./records.ts";
import type { ClientState } from "./store.ts";

/** What the tabs of this browser tell each other. Never holds content. */
export type TabMessage =
  | { type: "records"; ids: RecordIds }
  | { type: "outbox" }
  | { type: "keys" }
  /** A new tab asks the one that is connected how things are. */
  | { type: "hello" }
  | {
      type: "status";
      phone: PhoneEvent | null;
      connection: ClientState["connection"];
      syncedAt: number | null;
      ready: boolean;
      keyRefused: boolean;
    }
  | { type: "linked" }
  | { type: "unlinked" };

const channel = new BroadcastChannel("lintumi");

export function tellTabs(message: TabMessage): void {
  channel.postMessage(message);
}

export function listenToTabs(run: (message: TabMessage) => void): void {
  channel.addEventListener("message", (event: MessageEvent<TabMessage>) => {
    run(event.data);
  });
}
