import type { Metadata } from "next";
import LeaderboardView from "@/components/LeaderboardView";
import PlayerShell from "@/components/PlayerShell";

export const metadata: Metadata = { title: "Leaderboard | ArenaPulse" };

// Public: no AuthGuard, and `proxy.ts` does not match this route.
export default function LeaderboardPage() {
  return (
    <PlayerShell>
      <LeaderboardView />
    </PlayerShell>
  );
}
