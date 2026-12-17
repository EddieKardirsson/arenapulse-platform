"use client";

import { Coins, House, Play, RotateCw, Star } from "lucide-react";
import Link from "next/link";
import { useEffect, useRef, type KeyboardEvent } from "react";
import { formatDailyBadge, formatSurvival } from "@/lib/format";
import type { SubmitOutcome } from "@/lib/runApi";
import type { RunMode, RunResultPayload } from "@/types/game-bridge";

const WEAPON_NAMES: Record<string, string> = {
  weapon_pulse_blaster: "Pulse Blaster",
  weapon_arc_lance: "Arc Lance",
  weapon_nova_orb: "Nova Orb",
};

// Keys the dialog uses itself. Unity listens on `window`, so they must not bubble that far.
const DIALOG_KEYS = new Set(["Tab", "Enter", " ", "Escape"]);

interface RunSummaryOverlayProps {
  result: RunResultPayload;
  mode: RunMode;
  seed?: number;
  submission: SubmitOutcome | { status: "saving" };
  startState: "idle" | "starting" | "failed";
  onPlayAgain: () => void;
  onRetrySync: () => void;
  onDismiss: () => void;
}

export default function RunSummaryOverlay({
  result,
  mode,
  seed,
  submission,
  startState,
  onPlayAgain,
  onRetrySync,
  onDismiss,
}: Readonly<RunSummaryOverlayProps>) {
  const dialogRef = useRef<HTMLDivElement>(null);
  const playAgainRef = useRef<HTMLButtonElement>(null);
  const isStarting = startState === "starting";

  // Focuses the primary action on open, and again if the focused control disappears.
  useEffect(() => {
    if (!dialogRef.current?.contains(document.activeElement)) playAgainRef.current?.focus({ preventScroll: true });
  }, [submission.status]);

  function isolateKey(event: KeyboardEvent<HTMLDivElement>) {
    if (DIALOG_KEYS.has(event.key)) event.stopPropagation();
  }

  function handleKeyDown(event: KeyboardEvent<HTMLDivElement>) {
    isolateKey(event);
    if (event.key === "Escape") onDismiss();
    if (event.key !== "Tab") return;

    const controls = [...(dialogRef.current?.querySelectorAll<HTMLElement>("button, a[href]") ?? [])];
    const edge = event.shiftKey ? controls[0] : controls.at(-1);
    if (document.activeElement !== edge) return;
    event.preventDefault();
    (event.shiftKey ? controls.at(-1) : controls[0])?.focus();
  }

  const stats = [
    { label: "Survival Time", value: formatSurvival(result.durationSeconds) },
    { label: "Score", value: result.score.toLocaleString("en-US") },
    { label: "Enemies Defeated", value: result.enemiesDefeated.toLocaleString("en-US") },
    { label: "Level Reached", value: result.finalLevel },
    { label: "Weapon", value: WEAPON_NAMES[result.weaponUsedCode] ?? result.weaponUsedCode },
  ];
  const isNewBest = submission.status === "saved" && submission.reward?.isNewBestScore === true;

  return (
    <div
      className="absolute inset-0 flex overflow-y-auto bg-void/85 p-3 sm:p-6"
      onClick={(event) => event.stopPropagation()}
    >
      <div
        ref={dialogRef}
        role="dialog"
        aria-modal="true"
        aria-labelledby="run-summary-title"
        onKeyDown={handleKeyDown}
        onKeyUp={isolateKey}
        onKeyPress={isolateKey}
        className={`m-auto w-full max-w-xl rounded-sm border border-t-2 border-rail bg-deck p-4 text-center sm:p-6 ${
          result.survived ? "border-t-arc" : "border-t-hazard"
        }`}
      >
        <h2
          id="run-summary-title"
          className={`inline-block rounded-sm border px-5 py-1 font-display text-2xl font-bold tracking-widest sm:text-3xl ${
            result.survived ? "border-arc text-arc" : "border-hazard text-hazard"
          }`}
        >
          {result.survived ? "VICTORY" : "DEFEAT"}
        </h2>
        {mode === "daily" && (
          <p className="mt-3 text-sm font-semibold text-haze">
            {seed === undefined ? "Daily Challenge" : formatDailyBadge(seed)}
          </p>
        )}
        {isNewBest && (
          <p className="mt-3 flex items-center justify-center gap-2 font-display font-semibold text-pulse">
            <Star aria-hidden="true" className="size-4" />
            {mode === "daily" ? "New Best Daily Score" : "New Best Score"}
          </p>
        )}

        <dl className="mt-4 flex flex-wrap justify-center gap-2">
          {stats.map(({ label, value }) => (
            <div key={label} className="min-w-28 flex-1 rounded-sm border border-rail px-3 py-2">
              <dt className="text-sm text-haze">{label}</dt>
              <dd className="font-display text-lg font-bold tabular-nums">{value}</dd>
            </div>
          ))}
        </dl>

        <div role="status" className="mt-4 rounded-sm border border-rail bg-void p-3">
          <p className="flex items-center justify-center gap-2 font-display text-xl font-bold tabular-nums">
            <Coins aria-hidden="true" className="size-5 text-arc" />
            {submission.status === "saved" && submission.reward
              ? `+${submission.reward.coinsAwarded.toLocaleString("en-US")} Coins`
              : `+${result.coinsEarned.toLocaleString("en-US")} Coins earned`}
          </p>
          {submission.status === "saved" && (
            <p className="mt-1 text-sm text-haze">
              {submission.reward
                ? `Balance: ${submission.reward.newCoinBalance.toLocaleString("en-US")} Coins`
                : "This run was already saved."}
            </p>
          )}
          {submission.status === "saving" && <p className="mt-1 text-sm text-haze">Syncing run rewards…</p>}
          {submission.status === "pending" && <p className="mt-1 text-sm text-hazard">Queued for sync.</p>}
          {submission.status === "rejected" && (
            <p className="mt-1 text-sm text-hazard">The server rejected this run, so no coins were credited.</p>
          )}
        </div>
        {submission.status === "pending" && (
          <button type="button" onClick={onRetrySync} className="btn btn-secondary mt-3 h-10 gap-2 px-4">
            <RotateCw aria-hidden="true" className="size-4" />
            Retry Sync
          </button>
        )}

        {startState === "failed" && (
          <p role="alert" className="mt-4 text-sm text-hazard">
            Couldn&apos;t start a new run. Try again.
          </p>
        )}
        <div className="mt-4 flex flex-wrap justify-center gap-3">
          {/* aria-disabled rather than disabled, so the button keeps keyboard focus. */}
          <button
            ref={playAgainRef}
            type="button"
            aria-disabled={isStarting}
            onClick={() => {
              if (!isStarting) onPlayAgain();
            }}
            className="btn btn-primary gap-2 px-8"
          >
            <Play aria-hidden="true" className="size-5" />
            {isStarting ? "Starting run…" : "Play Again"}
          </button>
          <Link href="/hub" className="btn btn-secondary gap-2">
            <House aria-hidden="true" className="size-5" />
            Return to Hub
          </Link>
        </div>
      </div>
    </div>
  );
}
