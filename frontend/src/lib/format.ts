/** Survival time as `MM:SS`. */
export function formatSurvival(totalSeconds: number): string {
  const minutes = Math.floor(totalSeconds / 60);
  const seconds = Math.floor(totalSeconds % 60);
  return `${String(minutes).padStart(2, "0")}:${String(seconds).padStart(2, "0")}`;
}

// An explicit locale keeps server and client output identical; the time zone is the viewer's.
const shortDate = new Intl.DateTimeFormat("en-US", { month: "short", day: "numeric", year: "numeric" });

/** ISO timestamp as a short date, e.g. `Dec 16, 2026`. */
export function formatShortDate(isoTimestamp: string): string {
  return shortDate.format(new Date(isoTimestamp));
}

// Challenge days are UTC, so these pin the time zone: a local one could show the previous day.
const utcDate = new Intl.DateTimeFormat("en-US", { month: "short", day: "numeric", year: "numeric", timeZone: "UTC" });
const utcTime = new Intl.DateTimeFormat("en-US", {
  hour: "2-digit",
  minute: "2-digit",
  hourCycle: "h23",
  timeZone: "UTC",
});

/** A `YYYY-MM-DD` challenge date, e.g. `Dec 17, 2026`. */
export function formatUtcDate(date: string): string {
  return utcDate.format(new Date(`${date}T00:00:00Z`));
}

/** ISO timestamp as its UTC clock time, e.g. `00:00 UTC`. */
export function formatUtcTime(isoTimestamp: string): string {
  return `${utcTime.format(new Date(isoTimestamp))} UTC`;
}

export function formatDailyBadge(seed: number): string {
  return `Daily Challenge · Seed ${seed}`;
}
