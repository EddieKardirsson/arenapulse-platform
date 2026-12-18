"use client";

import { Maximize, RotateCw } from "lucide-react";
import { useCallback, useEffect, useMemo, useRef, useState, type KeyboardEvent } from "react";
import { Unity, useUnityContext, type UnityInstance } from "react-unity-webgl";
import RunSummaryOverlay from "@/components/game/RunSummaryOverlay";
import { useAuth } from "@/context/AuthContext";
import { formatDailyBadge } from "@/lib/format";
import { getArmory, getProfile } from "@/lib/playerApi";
import {
  cachePendingRun,
  parseRunResult,
  readPendingRuns,
  startRun,
  submitPendingRun,
  type PendingRun,
  type SubmitOutcome,
} from "@/lib/runApi";
import type { InitPayload, PlayMode, RunMode, RunResultPayload } from "@/types/game-bridge";

const UNITY_CONFIG = {
  loaderUrl: "/game/Build/game.loader.js",
  dataUrl: "/game/Build/game.data.unityweb",
  frameworkUrl: "/game/Build/game.framework.js.unityweb",
  codeUrl: "/game/Build/game.wasm.unityweb",
  companyName: "ArenaPulse",
  productName: "ArenaPulse",
  productVersion: "0.1.4",
  webglContextAttributes: { preserveDrawingBuffer: false },
};

// Dispatched on `window` by ArenaPulseBridge.jslib once GameBridge.Start() has run.
const UNITY_READY_EVENT = "arenapulse:unity-ready";
// Sent after Unity's Play Again, and when a run ends there.
const RUN_RESTARTED_EVENT = "arenapulse:run-restarted";
const RUN_COMPLETED_EVENT = "arenapulse:run-completed";
const TARGET_DURATION_SECONDS = 180;
const INIT_TIMEOUT_MS = 60_000;

const SCROLL_KEYS = new Set(["ArrowUp", "ArrowDown", " "]);

const CONTROL_HINTS = [
  { keys: "WASD / Arrows / Left Stick", action: "Move" },
  { keys: "P / Esc / Start", action: "Pause" },
  { keys: "1–3 / A", action: "Pick upgrade" },
  { keys: "Tab", action: "Leave the game" },
] as const;

// For an instance that finishes booting after the player has left the page. Unity looks its
// canvas up by id while shutting down, so it needs a hidden stand-in in the document.
async function quitOrphanedInstance(instance: UnityInstance) {
  const standIn = document.createElement("canvas");
  standIn.id = instance.Module.canvas?.id ?? "";
  standIn.style.display = "none";
  document.body.appendChild(standIn);
  instance.Module.canvas = standIn;
  try {
    await instance.Quit();
  } finally {
    standIn.remove();
  }
}

type InitState =
  | { kind: "idle" }
  | { kind: "syncing" }
  | { kind: "synced" }
  | { kind: "failed"; canRetry: boolean };

// The latest run's result, shown by the post-run overlay.
type LastRun = { payload: RunResultPayload } & (SubmitOutcome | { status: "saving" });

async function buildInitPayload(mode: RunMode, signal: AbortSignal): Promise<InitPayload> {
  const [profile, armory, run] = await Promise.all([getProfile(signal), getArmory(signal), startRun(mode, signal)]);
  const { seed, dailySeedId } = run;

  return {
    runSessionId: run.runSessionId,
    playerId: profile.userId,
    displayName: profile.username,
    equippedWeaponCode: profile.equippedWeaponCode,
    equippedPerkCodes: profile.equippedPerkCodes,
    unlockedItemCodes: armory.items.filter((item) => item.isUnlocked).map((item) => item.code),
    targetDurationSeconds: TARGET_DURATION_SECONDS,
    mode,
    ...(mode === "daily" && seed !== null && dailySeedId !== null ? { seed, dailySeedId } : {}),
  };
}

// What the overlay says about a finished run.
interface FinishedRun {
  runSessionId: string;
  mode: RunMode;
  seed?: number;
}

// Guests play the starter loadout with no account. Every call mints a new session id, because
// Unity rejects a repeated one. No `seed` or `dailySeedId`: `JsonUtility` can't read `null`.
function buildGuestPayload(): InitPayload {
  return {
    runSessionId: crypto.randomUUID(),
    playerId: "00000000-0000-0000-0000-000000000000",
    displayName: "GUEST",
    equippedWeaponCode: "weapon_pulse_blaster",
    equippedPerkCodes: [],
    unlockedItemCodes: ["weapon_pulse_blaster"],
    targetDurationSeconds: TARGET_DURATION_SECONDS,
    mode: "standard",
  };
}

export default function UnityGameWrapper({ mode }: Readonly<{ mode: PlayMode }>) {
  // No unload() on unmount: <Unity> already quits a running instance itself.
  const {
    unityProvider,
    isLoaded,
    loadingProgression,
    initialisationError,
    sendMessage,
    UNSAFE__unityInstance: unityInstance,
  } = useUnityContext(UNITY_CONFIG);
  const canvasRef = useRef<HTMLCanvasElement>(null);
  const isMountedRef = useRef(false);
  const { user } = useAuth();
  const userId = user?.userId;
  const lifetimeRef = useRef<AbortController | null>(null);
  const deliveryRef = useRef<Promise<void>>(Promise.resolve());
  const inFlightCountRef = useRef(0);
  const latestRequestRef = useRef(0);
  const sentPayloadsRef = useRef(new WeakSet<InitPayload>());
  // Every session opened on this visit, so a finished run keeps its own mode and seed.
  const sessionsRef = useRef(new Map<string, InitPayload>());
  const [initState, setInitState] = useState<InitState>({ kind: "idle" });
  const [outbox, setOutbox] = useState<InitPayload[]>([]);
  const [lastRun, setLastRun] = useState<LastRun | null>(null);
  const [unsavedCount, setUnsavedCount] = useState(0);
  const [isRetrying, setIsRetrying] = useState(false);
  const [hasBadResult, setHasBadResult] = useState(false);
  // A guest's finished run. It lives only here: never cached, never submitted.
  const [guestResult, setGuestResult] = useState<RunResultPayload | null>(null);
  // Set only by a run that finishes on this visit, so resubmitted old results stay quiet.
  const [finishedRun, setFinishedRun] = useState<FinishedRun | null>(null);
  const [startState, setStartState] = useState<"idle" | "starting" | "failed">("idle");
  const frameRef = useRef<HTMLDivElement>(null);
  const isStartingRef = useRef(false);
  const wasSummaryOpenRef = useRef(false);

  // <Unity> cannot quit an instance that does not exist yet, so catch it on arrival.
  const provider = useMemo(
    () => ({
      ...unityProvider,
      setUnityInstance: (instance: UnityInstance | null) => {
        if (instance && !isMountedRef.current) void quitOrphanedInstance(instance);
        else unityProvider.setUnityInstance(instance);
      },
    }),
    [unityProvider],
  );

  useEffect(() => {
    isMountedRef.current = true;
    return () => {
      isMountedRef.current = false;
    };
  }, []);

  // Fetches the player's loadout for Unity. Every restart needs its own answer, so only a repeated
  // `unity-ready` is ignored. Requests may overlap, but their payloads are queued in call order:
  // an older run session id can never arrive after a newer one.
  const initializeUnityRun = useCallback(async ({ isRestart = false } = {}) => {
    const lifetime = lifetimeRef.current?.signal;
    // Guests make no requests, so their payload is queued at once.
    if (mode === "guest") {
      if (!lifetime) return false;
      const payload = buildGuestPayload();
      setOutbox((queued) => [...queued, payload]);
      setGuestResult(null);
      setHasBadResult(false);
      return true;
    }
    if (!lifetime || (!isRestart && inFlightCountRef.current > 0)) return false;
    inFlightCountRef.current += 1;
    const requestNumber = ++latestRequestRef.current;
    setInitState({ kind: "syncing" });

    const request = buildInitPayload(mode, AbortSignal.any([lifetime, AbortSignal.timeout(INIT_TIMEOUT_MS)])).catch(
      () => null,
    );
    const earlier = deliveryRef.current;
    const delivery = (async () => {
      await earlier;
      const payload = await request;
      if (lifetime.aborted) return;
      inFlightCountRef.current -= 1;
      if (payload) {
        sessionsRef.current.set(payload.runSessionId, payload);
        setOutbox((queued) => [...queued, payload]);
      }
      if (requestNumber !== latestRequestRef.current) return;
      // Retrying a first sync would restart a run already in play, so only restarts offer it.
      setInitState(payload ? { kind: "synced" } : { kind: "failed", canRetry: isRestart });
      // A new run is on its way to Unity, so the finished one's summary can go.
      if (payload && isRestart) setFinishedRun(null);
    })();
    deliveryRef.current = delivery;
    await delivery;
    return (await request) !== null;
  }, [mode]);

  // Posts a cached result and reflects the outcome. An older retried run never replaces a newer one.
  const submitRun = useCallback(async (run: PendingRun) => {
    const outcome = await submitPendingRun(run);
    if (!isMountedRef.current) return;
    setUnsavedCount(readPendingRuns(run.userId).length);
    setLastRun((current) =>
      !current || current.payload.runSessionId === run.payload.runSessionId
        ? { payload: run.payload, ...outcome }
        : current,
    );
  }, []);

  useEffect(() => {
    const lifetime = new AbortController();
    lifetimeRef.current = lifetime;
    const onUnityReady = () => void initializeUnityRun();
    const onRunRestarted = () => {
      // Unity is already playing the new run.
      setFinishedRun(null);
      void initializeUnityRun({ isRestart: true });
    };
    window.addEventListener(UNITY_READY_EVENT, onUnityReady);
    window.addEventListener(RUN_RESTARTED_EVENT, onRunRestarted);
    return () => {
      window.removeEventListener(UNITY_READY_EVENT, onUnityReady);
      window.removeEventListener(RUN_RESTARTED_EVENT, onRunRestarted);
      lifetime.abort();
      lifetimeRef.current = null;
      deliveryRef.current = Promise.resolve();
      inFlightCountRef.current = 0;
    };
  }, [initializeUnityRun]);

  useEffect(() => {
    // Guest runs are never cached or submitted, and earlier cached runs stay untouched.
    if (!userId || mode === "guest") return;
    const onRunCompleted = (event: Event) => {
      const detail: unknown = event instanceof CustomEvent ? event.detail : undefined;
      const payload = parseRunResult(detail);
      setHasBadResult(!payload);
      if (!payload) {
        console.error("[ArenaPulse] Malformed run result", detail);
        return;
      }
      if (process.env.NODE_ENV !== "production") console.debug("[ArenaPulse] RunResult", payload);

      const run = { userId, payload };
      cachePendingRun(run);
      setLastRun({ payload, status: "saving" });
      const session = sessionsRef.current.get(payload.runSessionId);
      setFinishedRun({ runSessionId: payload.runSessionId, mode: session?.mode ?? mode, seed: session?.seed });
      setStartState("idle");
      void submitRun(run);
    };

    window.addEventListener(RUN_COMPLETED_EVENT, onRunCompleted);
    // Results left over from an interrupted visit.
    readPendingRuns(userId).forEach((run) => void submitRun(run));
    return () => window.removeEventListener(RUN_COMPLETED_EVENT, onRunCompleted);
  }, [userId, mode, submitRun]);

  useEffect(() => {
    if (mode !== "guest") return;
    const onGuestRunCompleted = (event: Event) => {
      const detail: unknown = event instanceof CustomEvent ? event.detail : undefined;
      const payload = parseRunResult(detail);
      setHasBadResult(!payload);
      setGuestResult(payload);
      if (!payload) console.error("[ArenaPulse] Malformed run result", detail);
      else if (process.env.NODE_ENV !== "production") console.debug("[ArenaPulse] RunResult (guest)", payload);
    };

    window.addEventListener(RUN_COMPLETED_EVENT, onGuestRunCompleted);
    return () => window.removeEventListener(RUN_COMPLETED_EVENT, onGuestRunCompleted);
  }, [mode]);

  // sendMessage does nothing until the Unity instance exists, and the ready event can beat it
  // there, so fetched payloads wait here for the instance.
  useEffect(() => {
    if (!unityInstance) return;
    for (const payload of outbox) {
      if (sentPayloadsRef.current.has(payload)) continue;
      sentPayloadsRef.current.add(payload);
      if (process.env.NODE_ENV !== "production") console.debug("[ArenaPulse] InitializeRun", payload);
      sendMessage("GameBridge", "InitializeRun", JSON.stringify(payload));
    }
  }, [outbox, unityInstance, sendMessage]);

  async function retryPendingRuns() {
    if (!userId) return;
    setIsRetrying(true);
    await Promise.all(readPendingRuns(userId).map(submitRun));
    setIsRetrying(false);
  }

  // The overlay stays up until the new session id arrives: Unity resets as soon as it gets it.
  async function playAgain() {
    // Nothing to wait for, so no "Starting run…" state.
    if (mode === "guest") {
      void initializeUnityRun({ isRestart: true });
      return;
    }
    if (isStartingRef.current) return;
    isStartingRef.current = true;
    setStartState("starting");
    const started = await initializeUnityRun({ isRestart: true });
    isStartingRef.current = false;
    setStartState(started ? "idle" : "failed");
  }

  function enterFullscreen() {
    // The frame rather than the canvas, so the post-run overlay is visible in fullscreen too.
    void frameRef.current?.requestFullscreen?.().then(focusCanvas, () => undefined);
  }

  const summary = lastRun && lastRun.payload.runSessionId === finishedRun?.runSessionId ? lastRun : null;
  const isSummaryOpen = summary !== null || guestResult !== null;

  useEffect(() => {
    if (wasSummaryOpenRef.current && !isSummaryOpen) canvasRef.current?.focus({ preventScroll: true });
    wasSummaryOpenRef.current = isSummaryOpen;
  }, [isSummaryOpen]);

  // Unity takes keyboard focus once it loads, unless the player has since moved on to other controls.
  useEffect(() => {
    if (!isLoaded) return;
    const active = document.activeElement;
    if (!active || active === document.body || frameRef.current?.contains(active)) {
      canvasRef.current?.focus({ preventScroll: true });
    }
  }, [isLoaded]);

  // <Unity> only passes id, style, className and tabIndex to its canvas, so the rest is set here.
  useEffect(() => {
    canvasRef.current?.setAttribute("aria-label", "ArenaPulse game canvas");
    canvasRef.current?.setAttribute("aria-describedby", "game-controls");
  }, [isLoaded]);

  // Unity cancels every Tab on `window`, which traps keyboard users in the game. Stopping Tab at
  // `document` keeps it from Unity (and never cancels it), so the browser moves focus as usual.
  // React and the post-run overlay's own Tab handling run earlier in the bubble, so are unaffected.
  useEffect(() => {
    const releaseTab = (event: globalThis.KeyboardEvent) => {
      if (event.key === "Tab" && !event.ctrlKey && !event.altKey && !event.metaKey) event.stopPropagation();
    };
    document.addEventListener("keydown", releaseTab);
    return () => document.removeEventListener("keydown", releaseTab);
  }, []);

  const percent = Math.round(loadingProgression * 100);
  // The newest session Unity was given. Hidden after a failed sync, when it may no longer apply.
  const activeSeed = initState.kind === "failed" ? undefined : outbox.at(-1)?.seed;
  const failedStatus =
    mode === "daily"
      ? `Couldn't start the daily challenge session, so this run isn't confirmed as today's challenge.${initState.kind === "failed" && !initState.canRetry ? " Reload to try again." : ""}`
      : "Couldn't sync your loadout. Playing with default gear.";
  const loadoutStatus =
    initState.kind === "failed"
      ? failedStatus
      : initState.kind === "syncing" || (initState.kind === "synced" && !unityInstance)
        ? "Syncing loadout…"
        : initState.kind === "synced"
          ? "Loadout synced."
          : null;

  let runStatus: string | null = null;
  if (hasBadResult) runStatus = "Couldn't read the last run's result, so it wasn't saved.";
  else if (isRetrying || lastRun?.status === "saving") runStatus = "Saving run…";
  else if (unsavedCount > 0) runStatus = unsavedCount === 1 ? "1 run not saved yet." : `${unsavedCount} runs not saved yet.`;
  else if (lastRun?.status === "rejected") runStatus = "The server rejected that run's result.";
  else if (lastRun?.status === "saved") {
    runStatus = lastRun.reward ? `Run saved. +${lastRun.reward.coinsAwarded} coins.` : "Run saved.";
  }
  const hasRunProblem = hasBadResult || unsavedCount > 0 || lastRun?.status === "rejected";

  function focusCanvas() {
    canvasRef.current?.focus({ preventScroll: true });
  }

  function preventPageScroll(event: KeyboardEvent<HTMLDivElement>) {
    if (SCROLL_KEYS.has(event.key)) event.preventDefault();
  }

  return (
    <div className="mx-auto w-full max-w-[1280px]">
      <div
        ref={frameRef}
        role="group"
        aria-label="ArenaPulse game"
        onClick={focusCanvas}
        onKeyDown={preventPageScroll}
        className="relative aspect-video w-full overflow-hidden rounded-lg border border-arc/40 bg-slate-900 shadow-[0_0_32px_-8px_var(--color-arc)] focus-within:border-arc [&:fullscreen]:aspect-auto [&:fullscreen]:max-w-none [&:fullscreen]:rounded-none [&:fullscreen]:border-0"
      >
        <Unity
          ref={canvasRef}
          unityProvider={provider}
          tabIndex={0}
          // Inset, because the frame clips anything drawn outside the canvas.
          className="block h-full w-full focus-visible:outline-offset-[-4px]"
        />

        {!isLoaded && (
          <div className="absolute inset-0 flex flex-col items-center justify-center gap-4 bg-slate-900 p-4 text-center sm:gap-6">
            {initialisationError ? (
              <p role="alert" className="font-display text-lg font-bold text-hazard">
                The arena failed to start. Reload the page to try again.
              </p>
            ) : (
              <>
                <p className="font-display text-base font-bold tracking-widest text-arc sm:text-2xl">
                  INITIALIZING ARENA...
                </p>
                <div className="flex w-full max-w-md items-center gap-3">
                  <div
                    role="progressbar"
                    aria-label="Arena loading progress"
                    aria-valuemin={0}
                    aria-valuemax={100}
                    aria-valuenow={percent}
                    className="h-3 flex-1 overflow-hidden rounded-full border border-rail bg-void"
                  >
                    <div
                      className="h-full bg-arc motion-safe:animate-pulse motion-safe:transition-[width] motion-safe:duration-300"
                      style={{ width: `${percent}%` }}
                    />
                  </div>
                  <span className="w-12 text-right font-display font-semibold tabular-nums">{percent}%</span>
                </div>
              </>
            )}
          </div>
        )}

        {summary && finishedRun && (
          <RunSummaryOverlay
            variant="player"
            mode={finishedRun.mode}
            seed={finishedRun.seed}
            result={summary.payload}
            submission={isRetrying && summary.status !== "saved" ? { status: "saving" } : summary}
            startState={startState}
            onPlayAgain={() => void playAgain()}
            onRetrySync={() => void retryPendingRuns()}
            onDismiss={() => setFinishedRun(null)}
          />
        )}

        {mode === "guest" && guestResult && (
          <RunSummaryOverlay
            variant="guest"
            result={guestResult}
            isSignedIn={Boolean(user)}
            onPlayAgain={() => void playAgain()}
            onDismiss={() => setGuestResult(null)}
          />
        )}
      </div>

      <dl id="game-controls" aria-label="Game controls" className="mt-2 flex flex-wrap gap-x-6 gap-y-1 text-xs text-haze">
        {CONTROL_HINTS.map(({ keys, action }) => (
          <div key={action} className="flex gap-1.5">
            <dt className="font-semibold text-frost">{keys}</dt>
            <dd>{action}</dd>
          </div>
        ))}
      </dl>

      <div className="mt-3 flex flex-wrap items-center justify-between gap-4">
        <div role="status" className="min-w-0 flex-1 text-sm">
          {mode === "guest" && <p className="font-display font-semibold text-pulse">Guest Trial · Unranked</p>}
          {activeSeed !== undefined && <p className="font-display font-semibold text-pulse">{formatDailyBadge(activeSeed)}</p>}
          <p className={initState.kind === "failed" ? "text-hazard" : "text-haze"}>
            {loadoutStatus} {initState.kind !== "failed" && "Click the arena to give it keyboard focus."}
          </p>
          {runStatus && <p className={hasRunProblem ? "text-hazard" : "text-haze"}>{runStatus}</p>}
        </div>
        {initState.kind === "failed" && initState.canRetry && (
          <button
            type="button"
            onClick={() => void initializeUnityRun({ isRestart: true })}
            className="btn btn-secondary h-10 shrink-0 gap-2 px-4"
          >
            <RotateCw aria-hidden="true" className="size-4" />
            Retry sync
          </button>
        )}
        {unsavedCount > 0 && !isRetrying && (
          <button type="button" onClick={() => void retryPendingRuns()} className="btn btn-secondary h-10 shrink-0 gap-2 px-4">
            <RotateCw aria-hidden="true" className="size-4" />
            Retry save
          </button>
        )}
        <button
          type="button"
          onClick={enterFullscreen}
          disabled={!isLoaded}
          className="btn btn-secondary h-10 shrink-0 gap-2 px-4 disabled:cursor-not-allowed disabled:opacity-50 disabled:hover:border-edge disabled:hover:text-frost"
        >
          <Maximize aria-hidden="true" className="size-4" />
          Fullscreen
        </button>
      </div>
    </div>
  );
}
