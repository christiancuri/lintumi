import { create } from "zustand";

/** What is being written, by conversation. In memory only. */
export interface Draft {
  body: string;
  files: File[];
  /** Null follows the conversation. */
  simId: string | null;
  /** The same for phones that do not name their lines. */
  sim: 1 | 2 | null;
}

const EMPTY: Draft = { body: "", files: [], simId: null, sim: null };

const useDrafts = create<Record<string, Draft>>(() => ({}));

export function useDraft(id: string): Draft {
  return useDrafts((drafts) => drafts[id] ?? EMPTY);
}

export function changeDraft(id: string, change: Partial<Draft>): void {
  useDrafts.setState((drafts) => ({
    [id]: { ...EMPTY, ...drafts[id], ...change },
  }));
}

/** `simId` stays until the text that was sent can say it: `freeLine`. */
export function clearDraft(id: string, simId: string | null): void {
  useDrafts.setState({ [id]: { ...EMPTY, simId } });
}

/** Follows the conversation again, unless another line was chosen since. */
export function freeLine(id: string, simId: string | null): void {
  if (useDrafts.getState()[id]?.simId === simId) {
    changeDraft(id, { simId: null });
  }
}
