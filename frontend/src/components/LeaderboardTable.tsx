"use client";

import { useAuth } from "@/context/AuthContext";
import { formatShortDate, formatSurvival } from "@/lib/format";
import type { LeaderboardEntry } from "@/lib/leaderboardApi";

const PODIUM = ["text-pulse", "text-arc", "text-frost"];

const HEAD = "px-3 py-3 text-left text-sm font-medium text-haze";
const CELL = "px-3 py-3";
const BADGE = "inline-block rounded-full border px-2 text-sm font-semibold";

/** Ranked runs. `compact` leaves out the kills and date columns. */
export default function LeaderboardTable({
  entries,
  caption,
  compact = false,
}: Readonly<{ entries: LeaderboardEntry[]; caption: string; compact?: boolean }>) {
  const { user } = useAuth();

  return (
    // Focusable so keyboard users can scroll it sideways on narrow screens.
    <div role="region" aria-label={caption} tabIndex={0} className="overflow-x-auto">
      <table className="w-full whitespace-nowrap">
        <caption className="sr-only">{caption}</caption>
        <thead className="border-b border-rail">
          <tr>
            <th scope="col" className={HEAD}>
              Rank
            </th>
            <th scope="col" className={HEAD}>
              Pilot
            </th>
            <th scope="col" className={`${HEAD} text-right`}>
              Score
            </th>
            {!compact && (
              <th scope="col" className={`${HEAD} text-right`}>
                Kills
              </th>
            )}
            <th scope="col" className={`${HEAD} text-right`}>
              Time
            </th>
            <th scope="col" className={HEAD}>
              Outcome
            </th>
            {!compact && (
              <th scope="col" className={HEAD}>
                Date
              </th>
            )}
          </tr>
        </thead>
        <tbody className="divide-y divide-rail tabular-nums">
          {entries.map((entry) => {
            const isOwn = entry.userId === user?.userId;
            const podium = PODIUM[entry.rank - 1];

            return (
              <tr key={entry.runId} className={isOwn ? "bg-void" : undefined}>
                <td
                  className={`${CELL} border-l-4 font-display font-bold ${isOwn ? "border-l-arc" : "border-l-transparent"} ${podium ? `text-lg ${podium}` : "text-haze"}`}
                >
                  #{entry.rank}
                </td>
                <th scope="row" className={`${CELL} text-left font-semibold`}>
                  {entry.displayName}
                  {isOwn && <span className={`${BADGE} ml-2 border-arc text-arc`}>You</span>}
                </th>
                <td className={`${CELL} text-right font-display font-bold`}>{entry.score.toLocaleString("en-US")}</td>
                {!compact && <td className={`${CELL} text-right`}>{entry.kills.toLocaleString("en-US")}</td>}
                <td className={`${CELL} text-right`}>{formatSurvival(entry.survivalSeconds)}</td>
                <td className={CELL}>
                  <span className={`${BADGE} ${entry.victory ? "border-arc text-arc" : "border-hazard text-hazard"}`}>
                    {entry.victory ? "Victory" : "Defeat"}
                  </span>
                </td>
                {!compact && <td className={`${CELL} text-haze`}>{formatShortDate(entry.completedAt)}</td>}
              </tr>
            );
          })}
        </tbody>
      </table>
    </div>
  );
}
