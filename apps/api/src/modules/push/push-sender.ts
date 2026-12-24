/** "unregistered": the token is dead and must be forgotten. */
export type PushResult = "sent" | "unregistered" | "failed";

export interface PushSender {
  /** Wakes the app behind a token. Carries no content. */
  wake(token: string): Promise<PushResult>;
}

/** For servers without Firebase: the phone finds commands when it looks. */
export const noPush: PushSender = {
  wake: async () => "sent",
};
