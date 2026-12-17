import { ApiError, authFetch, getSession } from "@/lib/auth";
import type { RunCompleteResponse, RunMode, RunResultPayload, RunStartResponse } from "@/types/game-bridge";

const PENDING_KEY = "arenapulse:pending-run-result";
// Long enough for a Render cold start.
const SUBMIT_TIMEOUT_MS = 60_000;

/** A result waiting to reach the server, tied to the player who earned it. */
export interface PendingRun {
  userId: string;
  payload: RunResultPayload;
}

export type SubmitOutcome =
  | { status: "saved"; reward: RunCompleteResponse | null }
  | { status: "rejected" }
  | { status: "pending" };

const isRecord = (value: unknown): value is Record<string, unknown> => typeof value === "object" && value !== null;
const isText = (value: unknown): value is string => typeof value === "string" && value.length > 0;
const isNumber = (value: unknown): value is number => typeof value === "number" && Number.isFinite(value);

function isRunResult(value: unknown): value is RunResultPayload {
  return (
    isRecord(value) &&
    isText(value.runSessionId) &&
    typeof value.survived === "boolean" &&
    [value.durationSeconds, value.enemiesDefeated, value.coinsEarned, value.score, value.finalLevel].every(isNumber) &&
    isText(value.weaponUsedCode) &&
    isText(value.completedAtUtc)
  );
}

/** Reads `event.detail` of `arenapulse:run-completed`: a JSON string or an already-parsed object. */
export function parseRunResult(detail: unknown): RunResultPayload | null {
  try {
    const value: unknown = typeof detail === "string" ? JSON.parse(detail) : detail;
    return isRunResult(value) ? value : null;
  } catch {
    return null;
  }
}

function readAll(): PendingRun[] {
  try {
    const value: unknown = JSON.parse(window.sessionStorage.getItem(PENDING_KEY) ?? "[]");
    if (!Array.isArray(value)) return [];
    return value.filter(
      (entry): entry is PendingRun => isRecord(entry) && isText(entry.userId) && isRunResult(entry.payload),
    );
  } catch {
    return [];
  }
}

function writeAll(runs: PendingRun[]): void {
  try {
    if (runs.length) window.sessionStorage.setItem(PENDING_KEY, JSON.stringify(runs));
    else window.sessionStorage.removeItem(PENDING_KEY);
  } catch (error) {
    // Storage can be full or blocked. The submission is still attempted.
    console.warn("[ArenaPulse] Couldn't cache the run result", error);
  }
}

const isSameRun = (a: PendingRun, b: PendingRun) => a.payload.runSessionId === b.payload.runSessionId;

export const readPendingRuns = (userId: string) => readAll().filter((run) => run.userId === userId);

export function cachePendingRun(run: PendingRun): void {
  writeAll([...readAll().filter((other) => !isSameRun(other, run)), run]);
}

const removePendingRun = (run: PendingRun) => writeAll(readAll().filter((other) => !isSameRun(other, run)));

/** `POST /api/runs/start`. Throws on a non-2xx or malformed response. */
export async function startRun(mode: RunMode, signal?: AbortSignal): Promise<RunStartResponse> {
  const response = await authFetch("/api/runs/start", {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ mode }),
    signal,
  });
  if (!response.ok) {
    throw new ApiError(`Couldn't start a run session (HTTP ${response.status}).`, response.status);
  }

  const body: unknown = await response.json().catch(() => null);
  if (!isRecord(body) || !isText(body.runSessionId)) {
    throw new ApiError("Unexpected run session response.", response.status);
  }

  return {
    runSessionId: body.runSessionId,
    mode,
    seed: isNumber(body.seed) ? body.seed : null,
    dailySeedId: isText(body.dailySeedId) ? body.dailySeedId : null,
  };
}

/** `POST /api/runs/complete`. Never throws; `pending` means it is worth retrying. */
export async function submitRunResult(payload: RunResultPayload, signal?: AbortSignal): Promise<SubmitOutcome> {
  const timeout = AbortSignal.timeout(SUBMIT_TIMEOUT_MS);

  try {
    const response = await authFetch("/api/runs/complete", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify(payload),
      signal: signal ? AbortSignal.any([signal, timeout]) : timeout,
    });

    // 409: an earlier attempt already recorded it.
    if (response.status === 409) return { status: "saved", reward: null };
    if (response.status === 400 || response.status === 422) return { status: "rejected" };
    if (!response.ok) return { status: "pending" };

    const body: unknown = await response.json().catch(() => null);
    const isReward =
      isRecord(body) && isText(body.runId) && isNumber(body.coinsAwarded) && isNumber(body.newCoinBalance);
    return { status: "saved", reward: isReward ? (body as unknown as RunCompleteResponse) : null };
  } catch {
    return { status: "pending" };
  }
}

// Shared across mounts, so returning to `/play` mid-request doesn't post the same run twice.
const inFlight = new Map<string, Promise<SubmitOutcome>>();

/** Submits a cached run and drops it from the cache once the server has given a final answer. */
export function submitPendingRun(run: PendingRun): Promise<SubmitOutcome> {
  // Never post one player's run with another player's token.
  if (getSession()?.userId !== run.userId) return Promise.resolve({ status: "pending" });

  const id = run.payload.runSessionId;
  let request = inFlight.get(id);
  if (!request) {
    request = submitRunResult(run.payload)
      .then((outcome) => {
        if (outcome.status !== "pending") removePendingRun(run);
        return outcome;
      })
      .finally(() => inFlight.delete(id));
    inFlight.set(id, request);
  }
  return request;
}
