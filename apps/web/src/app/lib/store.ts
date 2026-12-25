import { create } from "zustand";

import type { ContactPayload, PhoneEvent } from "@lintumi/common";

import type { PhoneCommand, TextMessage } from "./model.ts";
import type { Sim } from "./sims.ts";

export type LinkState =
  | "loading"
  | "unsupported"
  /** Waits for tabs with the version before to close. */
  | "blocked"
  | "none"
  | "linked";

export interface ClientState {
  link: LinkState;
  /** Why the linking screen is back. */
  notice: "unlinked" | null;
  /** False until the first texts are here, or there are none. */
  ready: boolean;
  /** Null until the server says. */
  phone: PhoneEvent | null;
  /** `lost` only after a failed attempt, not for every short break. */
  connection: "connecting" | "open" | "lost";
  syncedAt: number | null;
  /** The server gave a key that may not be the phone's; it is not used. */
  keyRefused: boolean;

  texts: ReadonlyMap<string, TextMessage>;
  contacts: ReadonlyMap<string, ContactPayload>;
  sims: ReadonlyMap<string, Sim>;
  commands: ReadonlyMap<string, PhoneCommand>;
  outbox: ReadonlyMap<string, PhoneCommand>;
  deleted: ReadonlySet<string>;
  hidden: ReadonlySet<string>;
}

const EMPTY: Omit<ClientState, "link" | "notice"> = {
  ready: false,
  phone: null,
  connection: "connecting",
  syncedAt: null,
  keyRefused: false,
  texts: new Map(),
  contacts: new Map(),
  sims: new Map(),
  commands: new Map(),
  outbox: new Map(),
  deleted: new Set(),
  hidden: new Set(),
};

export const useClient = create<ClientState>(() => ({
  link: "loading",
  notice: null,
  ...EMPTY,
}));

export function resetClient(
  link: LinkState,
  notice: ClientState["notice"] = null,
): void {
  useClient.setState({ link, notice, ...EMPTY });
}

/** A copy of `map` with these entries set, or removed when null. */
export function patched<T>(
  map: ReadonlyMap<string, T>,
  entries: Iterable<readonly [string, T | null]>,
): ReadonlyMap<string, T> {
  const next = new Map(map);
  for (const [id, value] of entries) {
    if (value === null) next.delete(id);
    else next.set(id, value);
  }
  return next;
}
