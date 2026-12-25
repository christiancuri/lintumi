import { useEffect, useState } from "react";
import type { RefObject } from "react";

import { buildInbox } from "./conversations.ts";
import type { Inbox, InboxSource } from "./conversations.ts";
import { useClient } from "./store.ts";

const PARTS = [
  "texts",
  "contacts",
  "sims",
  "commands",
  "outbox",
  "deleted",
  "hidden",
] as const;

let built: { from: InboxSource; inbox: Inbox } | undefined;

/** Built once for each change, however many components read it. */
export function selectInbox(state: InboxSource): Inbox {
  const last = built;
  if (last && PARTS.every((part) => last.from[part] === state[part])) {
    return last.inbox;
  }
  const inbox = buildInbox(state);
  built = { from: state, inbox };
  return inbox;
}

export const useInbox = (): Inbox => useClient(selectInbox);

/** The time, moving on every 30 seconds. */
export function useNow(): number {
  const [now, setNow] = useState(Date.now);
  useEffect(() => {
    const timer = setInterval(() => setNow(Date.now()), 30_000);
    return () => clearInterval(timer);
  }, []);
  // A text can be newer than the last tick.
  return Math.max(now, useClient((state) => state.syncedAt) ?? 0);
}

const isVisible = () =>
  document.visibilityState === "visible" && document.hasFocus();

/** Whether somebody is likely looking at the page. */
export function useAttention(): boolean {
  const [visible, setVisible] = useState(isVisible);
  useEffect(() => {
    const update = () => setVisible(isVisible());
    globalThis.addEventListener("focus", update);
    globalThis.addEventListener("blur", update);
    document.addEventListener("visibilitychange", update);
    return () => {
      globalThis.removeEventListener("focus", update);
      globalThis.removeEventListener("blur", update);
      document.removeEventListener("visibilitychange", update);
    };
  }, []);
  return visible;
}

/** True from the first time the element is near the screen. */
export function useSeen(ref: RefObject<Element | null>): boolean {
  const [seen, setSeen] = useState(false);
  useEffect(() => {
    if (seen || !ref.current) return;
    const observer = new IntersectionObserver(
      ([entry]) => entry?.isIntersecting && setSeen(true),
      { rootMargin: "300px" },
    );
    observer.observe(ref.current);
    return () => observer.disconnect();
  }, [ref, seen]);
  return seen;
}

/** Copies, and says so for two seconds. */
export function useCopy(): {
  copied: boolean;
  copy: (text: string) => Promise<boolean>;
} {
  const [copied, setCopied] = useState(false);
  useEffect(() => {
    if (!copied) return;
    const timer = setTimeout(() => setCopied(false), 2000);
    return () => clearTimeout(timer);
  }, [copied]);
  return {
    copied,
    async copy(text) {
      try {
        await navigator.clipboard.writeText(text);
        setCopied(true);
        return true;
      } catch {
        return false;
      }
    },
  };
}
