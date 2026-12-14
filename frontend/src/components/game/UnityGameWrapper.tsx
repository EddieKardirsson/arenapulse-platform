"use client";

import { Maximize } from "lucide-react";
import { useEffect, useMemo, useRef, type KeyboardEvent } from "react";
import { Unity, useUnityContext, type UnityInstance } from "react-unity-webgl";

const UNITY_CONFIG = {
  loaderUrl: "/game/Build/Build.loader.js",
  dataUrl: "/game/Build/Build.data.unityweb",
  frameworkUrl: "/game/Build/Build.framework.js.unityweb",
  codeUrl: "/game/Build/Build.wasm.unityweb",
  companyName: "ArenaPulse",
  productName: "ArenaPulse",
  productVersion: "0.1.0",
  webglContextAttributes: { preserveDrawingBuffer: false },
};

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

export default function UnityGameWrapper() {
  // No unload() on unmount: <Unity> already quits a running instance itself.
  const { unityProvider, isLoaded, loadingProgression, initialisationError, requestFullscreen } =
    useUnityContext(UNITY_CONFIG);
  const canvasRef = useRef<HTMLCanvasElement>(null);
  const isMountedRef = useRef(false);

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

  useEffect(() => {
    if (isLoaded) canvasRef.current?.focus({ preventScroll: true });
  }, [isLoaded]);

  const percent = Math.round(loadingProgression * 100);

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
        <p className="text-sm text-haze">Click the arena to give it keyboard focus.</p>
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
