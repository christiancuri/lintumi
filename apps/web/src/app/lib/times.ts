/** Dates and times, with the same rules as the phone's Times.kt. */

type DayKind = "today" | "yesterday" | "week" | "year" | "older";

function startOfDay(at: number, daysBack = 0): number {
  const date = new Date(at);
  date.setHours(0, 0, 0, 0);
  date.setDate(date.getDate() - daysBack);
  return date.getTime();
}

export function dayKind(at: number, now: number): DayKind {
  if (at >= startOfDay(now)) return "today";
  if (at >= startOfDay(now, 1)) return "yesterday";
  if (at >= startOfDay(now, 6)) return "week";
  const sameYear = new Date(at).getFullYear() === new Date(now).getFullYear();
  return sameYear ? "year" : "older";
}

export function sameDay(a: number, b: number): boolean {
  return startOfDay(a) === startOfDay(b);
}

export interface TimeWords {
  today: string;
  yesterday: string;
  justNow: string;
  minutesAgo(minutes: number): string;
}

export interface Times {
  clock(at: number): string;
  /** "December 19, 2026". */
  date(at: number): string;
  /** "14:32", "Wed", "Dec 19". */
  short(at: number, now: number): string;
  /** "Today", "Wednesday", "December 19". */
  day(at: number, now: number): string;
  /** "just now", "5 min ago", then as `short`. */
  ago(at: number, now: number): string;
}

const capitalized = (text: string) =>
  text.charAt(0).toUpperCase() + text.slice(1);

export function createTimes(locale: string, words: TimeWords): Times {
  // 12 or 24 hours as in the system, whatever the app's language is.
  const { hourCycle } = new Intl.DateTimeFormat(undefined, {
    hour: "numeric",
  }).resolvedOptions();
  const twelve = hourCycle === "h12" || hourCycle === "h11";
  const format = (options: Intl.DateTimeFormatOptions) => {
    const formatter = new Intl.DateTimeFormat(locale, options);
    return (at: number) => formatter.format(at);
  };
  const clock = format({
    hour: twelve ? "numeric" : "2-digit",
    minute: "2-digit",
    ...(hourCycle && { hourCycle }),
  });
  const weekdayShort = format({ weekday: "short" });
  const weekday = format({ weekday: "long" });
  const dayShort = format({ month: "short", day: "numeric" });
  const day = format({ month: "long", day: "numeric" });
  const dateShort = format({ dateStyle: "short" });
  const date = format({ dateStyle: "long" });

  const short = (at: number, now: number) => {
    switch (dayKind(at, now)) {
      case "today":
        return clock(at);
      case "yesterday":
      case "week":
        return weekdayShort(at).replace(/\.$/, "");
      case "year":
        return dayShort(at);
      case "older":
        return dateShort(at);
    }
  };

  return {
    clock,
    date,
    short,
    day(at, now) {
      switch (dayKind(at, now)) {
        case "today":
          return words.today;
        case "yesterday":
          return words.yesterday;
        case "week":
          return capitalized(weekday(at));
        case "year":
          return day(at);
        case "older":
          return date(at);
      }
    },
    ago(at, now) {
      const minutes = Math.floor((now - at) / 60_000);
      if (minutes < 1) return words.justNow;
      if (minutes < 60) return words.minutesAgo(minutes);
      return short(at, now);
    },
  };
}
