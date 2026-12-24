import { Icon } from "../../components/icon.tsx";
import { initialsOf, toneOf } from "../lib/avatar.ts";
import type { AvatarTone } from "../lib/avatar.ts";
import { cn } from "../lib/cn.ts";

const TONES: Record<AvatarTone, string> = {
  pink: "bg-[#f6dde8] text-[#83264f] dark:bg-[#4b2036] dark:text-[#ffc4dc]",
  blue: "bg-[#dde6fb] text-[#23438f] dark:bg-[#1e2f5c] dark:text-[#c2d2ff]",
  olive: "bg-[#e6e9c9] text-[#4c5210] dark:bg-[#363b14] dark:text-[#dde4a0]",
  teal: "bg-[#d8eeeb] text-[#0a5450] dark:bg-[#12403c] dark:text-[#a6e8e1]",
  grey: "bg-[#e2e8e6] text-[#3d4b48] dark:bg-[#263532] dark:text-[#c3d0cd]",
  code: "bg-[#ffe3cc] text-[#7a3100] dark:bg-[#4a2a12] dark:text-[#ffcda6]",
};

interface AvatarProps {
  title: string;
  person: boolean;
  /** Sends codes: a number sign, orange while the code is new. */
  code?: "new" | "old" | null;
}

export function Avatar({ title, person, code = null }: AvatarProps) {
  const tone = code === "new" ? "code" : toneOf(title, person && !code);
  return (
    <span
      aria-hidden="true"
      className={cn(
        "flex size-[42px] flex-none items-center justify-center rounded-full font-semibold",
        TONES[tone],
      )}
    >
      {code ? <Icon name="code" size={19} /> : (initialsOf(title) ?? "?")}
    </span>
  );
}
