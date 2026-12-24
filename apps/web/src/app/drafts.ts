import { create } from "zustand";

/** What is being written, by conversation. In memory only. */
export interface Draft {
  body: string;
  files: File[];
  /** Null follows the conversation. */
  sim: 1 | 2 | null;
}

const EMPTY: Draft = { body: "", files: [], sim: null };

const useDrafts = create<Record<string, Draft>>(() => ({}));

export function useDraft(id: string): Draft {
  return useDrafts((drafts) => drafts[id] ?? EMPTY);
}

export function changeDraft(id: string, change: Partial<Draft>): void {
  useDrafts.setState((drafts) => ({
    [id]: { ...EMPTY, ...drafts[id], ...change },
  }));
}

export function clearDraft(id: string): void {
  useDrafts.setState({ [id]: EMPTY });
}
