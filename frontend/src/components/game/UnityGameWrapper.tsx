"use client";

import { Maximize } from "lucide-react";
import { useCallback, useEffect, useMemo, useRef, useState, type KeyboardEvent } from "react";
import { Unity, useUnityContext, type UnityInstance } from "react-unity-webgl";
import { ApiError, authFetch } from "@/lib/auth";
import { getArmory, getProfile } from "@/lib/playerApi";
import type { InitPayload } from "@/types/game-bridge";

const UNITY_CONFIG = {
  loaderUrl: "/game/Build/game.loader.js",
  dataUrl: "/game/Build/game.data.unityweb",
  frameworkUrl: "/game/Build/game.framework.js.unityweb",
  codeUrl: "/game/Build/game.wasm.unityweb",
  companyName: "ArenaPulse",
  productName: "ArenaPulse",
  productVersion: "0.1.2",
  webglContextAttributes: { preserveDrawingBuffer: false },
};

// Dispatched on `window` by ArenaPulseBridge.jslib once GameBridge.Start() has run.
const UNITY_READY_EVENT = "arenapulse:unity-ready";
const TARGET_DURATION_SECONDS = 180;

const SCROLL_KEYS = new Set(["ArrowUp", "ArrowDown", " "]);

const CONTROL_HINTS = [
  { keys: "WASD / Arrows / Left Stick", action: "Move" },
  { keys: "P / Esc / Start", action: "Pause" },
  { keys: "1–3 / A", action: "Pick upgrade" },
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
  | { kind: "ready"; payload: InitPayload }
  | { kind: "failed" };

// `POST /api/runs/start` lands in EX-22 and answers `{ runSessionId }`. Until then the
// route is missing (404/405), so a client-side id keeps the loadout handshake testable.
async function resolveRunSessionId(signal: AbortSignal): Promise<string> {
  const response = await authFetch("/api/runs/start", { method: "POST", signal });
  if (response.status === 404 || response.status === 405) return crypto.randomUUID();
  if (!response.ok) throw new ApiError("Couldn't start a run session.", response.status);

  const body = (await response.json().catch(() => null)) as { runSessionId?: unknown } | null;
  if (typeof body?.runSessionId !== "string") throw new ApiError("Unexpected run session response.", response.status);
  return body.runSessionId;
}

async function buildInitPayload(signal: AbortSignal): Promise<InitPayload> {
  const [profile, armory, runSessionId] = await Promise.all([
    getProfile(signal),
    getArmory(signal),
    resolveRunSessionId(signal),
  ]);

  return {
    runSessionId,
    playerId: profile.userId,
    displayName: profile.username,
    equippedWeaponCode: profile.equippedWeaponCode,
    equippedPerkCodes: profile.equippedPerkCodes,
    unlockedItemCodes: armory.items.filter((item) => item.isUnlocked).map((item) => item.code),
    targetDurationSeconds: TARGET_DURATION_SECONDS,
  };
}

export default function UnityGameWrapper() {
  // No unload() on unmount: <Unity> already quits a running instance itself.
  const {
    unityProvider,
    isLoaded,
    loadingProgression,
    initialisationError,
    requestFullscreen,
    sendMessage,
    UNSAFE__unityInstance: unityInstance,
  } = useUnityContext(UNITY_CONFIG);
  const canvasRef = useRef<HTMLCanvasElement>(null);
  const isMountedRef = useRef(false);
  const inFlightRef = useRef<AbortController | null>(null);
  const sentPayloadRef = useRef<InitPayload | null>(null);
  const [initState, setInitState] = useState<InitState>({ kind: "idle" });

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

  // Fetches the player's loadout and hands it to Unity. Safe to call again for a new run
  // (EX-21 does so on `arenapulse:run-restarted`); calls during an in-flight fetch are ignored.
  const initializeUnityRun = useCallback(async () => {
    if (inFlightRef.current) return;
    const controller = new AbortController();
    inFlightRef.current = controller;
    setInitState({ kind: "syncing" });

    try {
      const payload = await buildInitPayload(controller.signal);
      if (!controller.signal.aborted) setInitState({ kind: "ready", payload });
    } catch {
      if (!controller.signal.aborted) setInitState({ kind: "failed" });
    } finally {
      if (inFlightRef.current === controller) inFlightRef.current = null;
    }
  }, []);

  useEffect(() => {
    const onUnityReady = () => void initializeUnityRun();
    window.addEventListener(UNITY_READY_EVENT, onUnityReady);
    return () => {
      window.removeEventListener(UNITY_READY_EVENT, onUnityReady);
      inFlightRef.current?.abort();
      inFlightRef.current = null;
    };
  }, [initializeUnityRun]);

  // sendMessage does nothing until the Unity instance exists, and the ready event can beat it
  // there, so a fetched payload waits here for the instance.
  useEffect(() => {
    if (initState.kind !== "ready" || !unityInstance) return;
    if (sentPayloadRef.current === initState.payload) return;
    sentPayloadRef.current = initState.payload;

    if (process.env.NODE_ENV !== "production") console.debug("[ArenaPulse] InitializeRun", initState.payload);
    sendMessage("GameBridge", "InitializeRun", JSON.stringify(initState.payload));
  }, [initState, unityInstance, sendMessage]);

  useEffect(() => {
    if (isLoaded) canvasRef.current?.focus({ preventScroll: true });
  }, [isLoaded]);

  const percent = Math.round(loadingProgression * 100);
  const loadoutStatus =
    initState.kind === "failed"
      ? "Couldn't sync your loadout. Playing with default gear."
      : initState.kind === "syncing" || (initState.kind === "ready" && !unityInstance)
        ? "Syncing loadout…"
        : initState.kind === "ready"
          ? "Loadout synced."
          : null;

  function focusCanvas() {
    canvasRef.current?.focus({ preventScroll: true });
  }

  function preventPageScroll(event: KeyboardEvent<HTMLDivElement>) {
    if (SCROLL_KEYS.has(event.key)) event.preventDefault();
  }

  return (
    <div className="mx-auto w-full max-w-[1280px]">
      <div
        role="group"
        aria-label="ArenaPulse game"
        onClick={focusCanvas}
        onKeyDown={preventPageScroll}
        className="relative aspect-video w-full overflow-hidden rounded-lg border border-arc/40 bg-slate-900 shadow-[0_0_32px_-8px_var(--color-arc)] focus-within:border-arc"
      >
        <Unity ref={canvasRef} unityProvider={provider} tabIndex={0} className="block h-full w-full" />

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
                <dl className="flex flex-wrap justify-center gap-x-6 gap-y-1 text-xs text-haze sm:text-sm">
                  {CONTROL_HINTS.map(({ keys, action }) => (
                    <div key={action} className="flex gap-2">
                      <dt className="font-semibold text-frost">{keys}</dt>
                      <dd>{action}</dd>
                    </div>
                  ))}
                </dl>
              </>
            )}
          </div>
        )}
      </div>

      <div className="mt-3 flex items-center justify-between gap-4">
        <p role="status" className={`text-sm ${initState.kind === "failed" ? "text-hazard" : "text-haze"}`}>
          {loadoutStatus} {initState.kind !== "failed" && "Click the arena to give it keyboard focus."}
        </p>
        <button
          type="button"
          onClick={() => requestFullscreen(true)}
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
