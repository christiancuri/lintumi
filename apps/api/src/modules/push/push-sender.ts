/** "unregistered": the token is dead and must be forgotten. */
export type PushResult = "sent" | "unregistered" | "failed";

/**
 * Android slows an app down that gets many urgent messages and shows nothing for
 * them. So "now" is only for a text to send; the rest can wait for the phone.
 */
export type Urgency = "now" | "soon";

export interface PushSender {
  /** Wakes the app behind a token. Carries no content. */
  wake(token: string, urgency: Urgency): Promise<PushResult>;
}

/** For servers without Firebase: the phone finds commands when it looks. */
export const noPush: PushSender = {
  wake: async () => "sent",
};
