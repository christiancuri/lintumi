import { PassThrough } from "node:stream";

/** A client this far behind is gone or stuck: it reconnects and syncs. */
const MAX_BUFFERED_BYTES = 64 * 1024;
export const PING_EVERY_MS = 20_000;

/** Server-sent events as a readable stream for the reply. */
export class EventStream extends PassThrough {
  readonly #ping: NodeJS.Timeout;

  constructor() {
    super();
    this.#ping = setInterval(() => this.#push(": ping\n\n"), PING_EVERY_MS);
    this.once("close", () => clearInterval(this.#ping));
  }

  sendEvent(event: string, payload: object): void {
    this.#push(`event: ${event}\ndata: ${JSON.stringify(payload)}\n\n`);
  }

  #push(text: string): void {
    if (this.destroyed || this.writableEnded) return;
    this.write(text);
    if (this.writableLength + this.readableLength > MAX_BUFFERED_BYTES) {
      this.destroy();
    }
  }
}
