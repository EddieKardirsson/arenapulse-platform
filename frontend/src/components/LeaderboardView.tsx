"use client";

import { LayoutDashboard, Play, RotateCw } from "lucide-react";
import Link from "next/link";
import { ResourceStatus, useApiResource } from "@/components/ApiResource";
import LeaderboardTable from "@/components/LeaderboardTable";
import { getLeaderboard } from "@/lib/leaderboardApi";

const loadTopRuns = (signal: AbortSignal) => getLeaderboard(25, signal);

export default function LeaderboardView() {
  const { data, error, isLoading, retry } = useApiResource(loadTopRuns);
  const refresh = () => {
    if (!isLoading) retry();
  };

  return (
    <>
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <h1 className="font-display text-3xl font-bold">Leaderboard</h1>
          <p className="mt-2 text-haze">The top 25 validated runs.</p>
        </div>
        {data && (
          <button type="button" onClick={refresh} aria-disabled={isLoading} className="btn btn-secondary h-10 gap-2 px-4">
            <RotateCw aria-hidden="true" className={`size-4 ${isLoading ? "motion-safe:animate-spin" : ""}`} />
            {isLoading ? "Refreshing…" : "Refresh"}
          </button>
        )}
      </div>

      {data ? (
        <>
          {error && (
            <div className="mt-8 rounded-sm border border-hazard bg-deck p-5">
              <p role="alert" className="text-hazard">
                {error}
              </p>
              <button type="button" onClick={refresh} className="btn btn-secondary mt-4 h-10 gap-2 px-4">
                <RotateCw aria-hidden="true" className="size-4" />
                Retry
              </button>
            </div>
          )}
          <div className="mt-8 rounded-sm border border-rail bg-deck p-3">
            {data.entries.length > 0 ? (
              <LeaderboardTable entries={data.entries} caption="Top 25 runs" />
            ) : (
              <p className="p-3">
                No validated runs recorded yet —{" "}
                <Link href="/play" className="font-semibold text-arc underline">
                  enter the Arena
                </Link>{" "}
                to claim #1!
              </p>
            )}
          </div>
        </>
      ) : (
        <ResourceStatus error={error} onRetry={retry} label="Loading the leaderboard…" />
      )}

      <div className="mt-8 flex flex-wrap gap-4">
        <Link href="/play" className="btn btn-primary gap-2 px-10">
          <Play aria-hidden="true" className="size-5" />
          Enter arena
        </Link>
        <Link href="/hub" className="btn btn-secondary gap-2">
          <LayoutDashboard aria-hidden="true" className="size-5" />
          Player hub
        </Link>
      </div>
    </>
  );
}
