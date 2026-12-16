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
