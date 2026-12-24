import type { AccountBundle } from "@lintumi/common";

import { UnlinkedError } from "./session.ts";

let bundle: AccountBundle | null = null;

/** The account's keys, in memory while this browser is linked. */
export function currentBundle(): AccountBundle {
  if (!bundle) throw new UnlinkedError();
  return bundle;
}

export function setBundle(next: AccountBundle | null): void {
  bundle = next;
}
