import type { Metadata } from "next";
import { Suspense } from "react";
import LeaderboardView from "@/components/LeaderboardView";
import PlayerShell from "@/components/PlayerShell";

export const metadata: Metadata = { title: "Leaderboard | ArenaPulse" };

// Public: no AuthGuard, and `proxy.ts` does not match this route.
export default function LeaderboardPage() {
  return (
    <PlayerShell>
      {/* The view reads `?mode=`, which needs a boundary on a prerendered page. */}
      <Suspense
        fallback={
          <p role="status" className="font-display text-lg text-haze">
            Loading the leaderboard…
          </p>
        }
      >
        <LeaderboardView />
      </Suspense>
    </PlayerShell>
  );
}
