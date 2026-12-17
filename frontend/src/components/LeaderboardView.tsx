"use client";

import { LayoutDashboard, Play, RotateCw } from "lucide-react";
import Link from "next/link";
import { useRouter, useSearchParams } from "next/navigation";
import type { KeyboardEvent } from "react";
import { ResourceStatus, useApiResource } from "@/components/ApiResource";
import LeaderboardTable from "@/components/LeaderboardTable";
import { formatUtcDate } from "@/lib/format";
import { getLeaderboard } from "@/lib/leaderboardApi";
import { toRunMode, type RunMode } from "@/types/game-bridge";

const TABS = [
  {
    mode: "standard",
    label: "Standard",
    caption: "Top 25 runs",
    empty: "No validated runs recorded yet —",
    emptyAction: "enter the Arena",
    emptyEnd: "to claim #1!",
    playHref: "/play",
    playLabel: "Enter arena",
  },
  {
    mode: "daily",
    label: "Daily",
    caption: "Top 25 daily challenge runs",
    empty: "No validated daily runs yet today — be the first!",
    emptyAction: "Play the Daily Challenge",
    emptyEnd: "",
    playHref: "/play?mode=daily",
    playLabel: "Play Daily Challenge",
  },
] as const;

const LOADERS = {
  standard: (signal: AbortSignal) => getLeaderboard({ limit: 25 }, signal),
  daily: (signal: AbortSignal) => getLeaderboard({ limit: 25, mode: "daily" }, signal),
};

export default function LeaderboardView() {
  const router = useRouter();
  // The URL holds the active tab, so deep links and the nav link stay in step with it.
  const mode = toRunMode(useSearchParams().get("mode"));
  const tab = TABS.find((candidate) => candidate.mode === mode) ?? TABS[0];

  function selectTab(next: RunMode) {
    if (next !== mode) router.replace(next === "daily" ? "/leaderboard?mode=daily" : "/leaderboard", { scroll: false });
  }

  // Arrow keys, Home and End move between tabs; only the active one is in the Tab order.
  function handleKeyDown(event: KeyboardEvent<HTMLButtonElement>, index: number) {
    const target = {
      ArrowLeft: (index + TABS.length - 1) % TABS.length,
      ArrowRight: (index + 1) % TABS.length,
      Home: 0,
      End: TABS.length - 1,
    }[event.key];
    if (target === undefined) return;
    event.preventDefault();
    const next = TABS[target].mode;
    document.getElementById(`leaderboard-tab-${next}`)?.focus();
    selectTab(next);
  }

  return (
    <>
      <h1 className="font-display text-3xl font-bold">Leaderboard</h1>
      <p className="mt-2 text-haze">The top 25 validated runs.</p>

      <div role="tablist" aria-label="Leaderboard mode" className="mt-6 flex gap-2 border-b border-rail">
        {TABS.map((candidate, index) => {
          const isActive = candidate.mode === mode;
          return (
            <button
              key={candidate.mode}
              id={`leaderboard-tab-${candidate.mode}`}
              type="button"
              role="tab"
              aria-selected={isActive}
              aria-controls="leaderboard-panel"
              tabIndex={isActive ? 0 : -1}
              onClick={() => selectTab(candidate.mode)}
              onKeyDown={(event) => handleKeyDown(event, index)}
              className={`border-b-2 px-5 py-2 font-display font-semibold ${
                isActive ? "border-arc text-arc" : "border-transparent text-haze hover:text-frost"
              }`}
            >
              {candidate.label}
            </button>
          );
        })}
      </div>

      <div id="leaderboard-panel" role="tabpanel" aria-labelledby={`leaderboard-tab-${mode}`}>
        {/* Keyed, so switching tabs aborts the old request and never shows its rows. */}
        <Board key={mode} tab={tab} />
      </div>

      <div className="mt-8 flex flex-wrap gap-4">
        <Link href={tab.playHref} className="btn btn-primary gap-2 px-10">
          <Play aria-hidden="true" className="size-5" />
          {tab.playLabel}
        </Link>
        <Link href="/hub" className="btn btn-secondary gap-2">
          <LayoutDashboard aria-hidden="true" className="size-5" />
          Player hub
        </Link>
      </div>
    </>
  );
}

function Board({ tab }: Readonly<{ tab: (typeof TABS)[number] }>) {
  const { data, error, isLoading, retry } = useApiResource(LOADERS[tab.mode]);
  const refresh = () => {
    if (!isLoading) retry();
  };

  if (!data) return <ResourceStatus error={error} onRetry={retry} label="Loading the leaderboard…" />;

  return (
    <>
      <div className="mt-6 flex flex-wrap items-center justify-between gap-4">
        <p className="text-haze">
          {tab.mode === "standard" && "All-time standard runs."}
          {tab.mode === "daily" && data.date && (
            <>
              {formatUtcDate(data.date)} (UTC) ·{" "}
              {data.seed === null ? "No challenge seed has been issued yet." : `Seed ${data.seed}`}
            </>
          )}
        </p>
        <button type="button" onClick={refresh} aria-disabled={isLoading} className="btn btn-secondary h-10 gap-2 px-4">
          <RotateCw aria-hidden="true" className={`size-4 ${isLoading ? "motion-safe:animate-spin" : ""}`} />
          {isLoading ? "Refreshing…" : "Refresh"}
        </button>
      </div>

      {error && (
        <div className="mt-6 rounded-sm border border-hazard bg-deck p-5">
          <p role="alert" className="text-hazard">
            {error}
          </p>
          <button type="button" onClick={refresh} className="btn btn-secondary mt-4 h-10 gap-2 px-4">
            <RotateCw aria-hidden="true" className="size-4" />
            Retry
          </button>
        </div>
      )}

      <div className="mt-6 rounded-sm border border-rail bg-deck p-3">
        {data.entries.length > 0 ? (
          <LeaderboardTable entries={data.entries} caption={tab.caption} />
        ) : (
          <p className="p-3">
            {tab.empty}{" "}
            <Link href={tab.playHref} className="font-semibold text-arc underline">
              {tab.emptyAction}
            </Link>{" "}
            {tab.emptyEnd}
          </p>
        )}
      </div>
    </>
  );
}
