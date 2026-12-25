import type { SimColor } from "@lintumi/common";

import { Icon } from "../../components/icon.tsx";
import { useT } from "../i18n/language.ts";
import { cn } from "../lib/cn.ts";
import type { Line } from "../lib/sims.ts";

const COLORS: Record<SimColor, string> = {
  blue: "text-sim-blue",
  violet: "text-sim-violet",
  pink: "text-sim-pink",
  green: "text-sim-green",
  gray: "text-sim-gray",
};

interface LineNameProps {
  line: Line;
  /** Instead of just the name. */
  text?: string;
  className?: string;
}

/** A line of the phone: its color on the glyph, its name in words. */
export function LineName({ line, text, className }: LineNameProps) {
  return (
    <span className={cn("flex min-w-0 items-center gap-1", className)}>
      <Icon name="sim" size={14} className={COLORS[line.color]} />
      <span className="truncate">{text ?? line.name}</span>
    </span>
  );
}

/** Only the glyph, where there is no room for the name. */
export function LineMark({ line }: { line: Line }) {
  const t = useT();
  const label = t.sim.line(line.name);
  return (
    <span role="img" aria-label={label} title={label}>
      <Icon name="sim" size={14} className={COLORS[line.color]} />
    </span>
  );
}
