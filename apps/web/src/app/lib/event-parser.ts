export interface ServerEvent {
  event: string;
  data: string;
}

/** Server-sent events from text that arrives in pieces. */
export class EventParser {
  #rest = "";

  push(text: string): ServerEvent[] {
    const blocks = (this.#rest + text).split("\n\n");
    this.#rest = blocks.pop() ?? "";
    return blocks.flatMap((block) => {
      let event = "message";
      const data: string[] = [];
      for (const line of block.split("\n")) {
        if (line.startsWith("event: ")) event = line.slice(7);
        if (line.startsWith("data: ")) data.push(line.slice(6));
      }
      // Pings are comments: a block without data.
      return data.length > 0 ? [{ event, data: data.join("\n") }] : [];
    });
  }
}
