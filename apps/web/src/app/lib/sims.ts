import type { SimPayload } from "@lintumi/common";

/** Names the lines of the phone; docs/api.md, section 4. */

export interface Sim extends SimPayload {
  id: string;
}

/** A line as every screen shows it. */
export interface Line extends Pick<SimPayload, "slot" | "number" | "color"> {
  /** Null when its record is not here. */
  id: string | null;
  name: string;
}

/** How a text or a command says its line. */
export interface SimRef {
  simId: string | null;
  sim: 1 | 2 | null;
}

function ownName({ label, carrier, number, slot }: Sim): string {
  const name =
    label?.trim() || carrier?.trim() || (slot ? `SIM ${slot}` : "SIM");
  const end = number?.replace(/\D/g, "").slice(-4);
  return end ? `${name} · ${end}` : name;
}

/** The lines by id. Two in the phone never read the same. */
export function nameLines(sims: Iterable<Sim>): ReadonlyMap<string, Line> {
  const named = [...sims].map((sim) => ({ sim, name: ownName(sim) }));
  const inPhone = named.filter(({ sim }) => sim.slot !== null);
  return new Map(
    named.map(({ sim, name }) => {
      const { id, slot, number, color } = sim;
      const twin =
        slot !== null &&
        inPhone.some((other) => other.sim.id !== id && other.name === name);
      const full = twin ? `${name} · SIM ${slot}` : name;
      return [id, { id, slot, number, color, name: full }];
    }),
  );
}

/** Those that can send now, the first slot first. */
export function linesInPhone(lines: ReadonlyMap<string, Line>): Line[] {
  return [...lines.values()]
    .filter((line) => line.slot !== null)
    .toSorted((a, b) => (a.slot ?? 0) - (b.slot ?? 0));
}

/**
 * The line of a text. A slot alone says little, as its SIM may have changed
 * since: it only counts for a text that is being sent.
 */
export function lineOf(
  { simId, sim }: SimRef,
  lines: ReadonlyMap<string, Line>,
  sending: boolean,
): Line | null {
  const known = simId ? lines.get(simId) : undefined;
  if (known) return known;
  if (sim === null) return null;
  if (sending) return linesInPhone(lines).find((l) => l.slot === sim) ?? null;
  if (!simId) return null;
  return {
    id: null,
    slot: null,
    number: null,
    color: "gray",
    name: `SIM ${sim}`,
  };
}

/** What the next text of a conversation goes out with. */
export function usualLine(
  inPhone: readonly Line[],
  { simId, sim }: SimRef,
): Line | undefined {
  const last = inPhone.find((line) =>
    simId ? line.id === simId : line.slot === sim,
  );
  return last ?? inPhone[0];
}
