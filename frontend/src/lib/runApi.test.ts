import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { ApiError, clearSession, getSession, saveSession, type AuthResponse } from "@/lib/auth";
import {
  cachePendingRun,
  parseRunResult,
  readPendingRuns,
  startRun,
  submitPendingRun,
  type PendingRun,
} from "@/lib/runApi";
import type { RunResultPayload } from "@/types/game-bridge";

const PENDING_KEY = "arenapulse:pending-run-result";
const API = "http://localhost:5283";

const SESSION: AuthResponse = {
  token: "test-token",
  expiresAtUtc: "2999-01-01T00:00:00Z",
  userId: "user-1",
  email: "pilot@example.com",
  username: "Pilot_01",
};

let nextId = 0;
const runResult = (overrides: Partial<RunResultPayload> = {}): RunResultPayload => ({
  runSessionId: `run-${++nextId}`,
  survived: true,
  durationSeconds: 122,
  enemiesDefeated: 210,
  coinsEarned: 95,
  score: 11_400,
  finalLevel: 11,
  weaponUsedCode: "weapon_pulse_blaster",
  completedAtUtc: "2026-12-17T10:00:00Z",
  ...overrides,
});
const pendingRun = (userId = SESSION.userId, overrides: Partial<RunResultPayload> = {}): PendingRun => ({
  userId,
  payload: runResult(overrides),
});

const reply = (status: number, body?: unknown) =>
  new Response(body === undefined ? null : JSON.stringify(body), {
    status,
    headers: { "Content-Type": "application/json" },
  });

let fetchMock: ReturnType<typeof vi.fn<typeof fetch>>;

beforeEach(() => {
  fetchMock = vi.fn<typeof fetch>();
  vi.stubGlobal("fetch", fetchMock);
});

afterEach(() => {
  vi.restoreAllMocks();
  vi.unstubAllGlobals();
  clearSession();
});

describe("parseRunResult", () => {
  it("accepts a valid object and a valid JSON string alike", () => {
    const payload = runResult();

    expect(parseRunResult(payload)).toEqual(payload);
    expect(parseRunResult(JSON.stringify(payload))).toEqual(payload);
  });

  it("keeps the fields it was given", () => {
    const parsed = parseRunResult(runResult({ survived: false, score: 0, durationSeconds: 0 }));

    expect(parsed).toMatchObject({ survived: false, score: 0, durationSeconds: 0 });
  });

  it.each(["{not json", "", "undefined", '{"runSessionId":'])("rejects the malformed JSON %j", (detail) => {
    expect(parseRunResult(detail)).toBeNull();
  });

  it.each([null, undefined, 42, true, "null", "[]", "42", []])("rejects the non-object %j", (detail) => {
    expect(parseRunResult(detail)).toBeNull();
  });

  it.each([
    "runSessionId",
    "survived",
    "durationSeconds",
    "enemiesDefeated",
    "coinsEarned",
    "score",
    "finalLevel",
    "weaponUsedCode",
    "completedAtUtc",
  ] as const)("rejects a result without %s", (field) => {
    const incomplete: Partial<RunResultPayload> = runResult();
    delete incomplete[field];

    expect(parseRunResult(incomplete)).toBeNull();
  });

  it.each([
    ["score", "5"],
    ["score", null],
    ["score", Number.NaN],
    ["durationSeconds", Number.POSITIVE_INFINITY],
    ["survived", "true"],
    ["survived", 1],
    ["runSessionId", ""],
    ["runSessionId", 7],
    ["weaponUsedCode", ""],
    ["completedAtUtc", ""],
    ["finalLevel", "11"],
  ])("rejects a result whose %s is %j", (field, value) => {
    expect(parseRunResult({ ...runResult(), [field]: value })).toBeNull();
  });

  it("ignores extra fields", () => {
    expect(parseRunResult({ ...runResult(), extra: true })).not.toBeNull();
  });
});

describe("the pending-run queue", () => {
  it("reads an empty queue when nothing was stored", () => {
    expect(readPendingRuns(SESSION.userId)).toEqual([]);
  });

  it("returns a cached run for its player", () => {
    const run = pendingRun();

    cachePendingRun(run);

    expect(readPendingRuns(SESSION.userId)).toEqual([run]);
  });

  it("stores the queue under one sessionStorage key", () => {
    const run = pendingRun();

    cachePendingRun(run);

    expect(JSON.parse(window.sessionStorage.getItem(PENDING_KEY) ?? "null")).toEqual([run]);
  });

  it("keeps several runs and replaces a run cached twice", () => {
    const first = pendingRun();
    const second = pendingRun();
    const changed = { ...first, payload: { ...first.payload, score: 1 } };

    cachePendingRun(first);
    cachePendingRun(second);
    cachePendingRun(changed);

    expect(readPendingRuns(SESSION.userId)).toEqual([second, changed]);
  });

  it("only returns the runs of the player who asks", () => {
    const mine = pendingRun("user-1");
    const theirs = pendingRun("user-2");
    cachePendingRun(mine);
    cachePendingRun(theirs);

    expect(readPendingRuns("user-1")).toEqual([mine]);
    expect(readPendingRuns("user-2")).toEqual([theirs]);
    expect(readPendingRuns("user-3")).toEqual([]);
  });

  it.each(["{not json", "null", "42", '{"runs":[]}', '"text"'])("treats the corrupted value %j as empty", (stored) => {
    window.sessionStorage.setItem(PENDING_KEY, stored);

    expect(readPendingRuns(SESSION.userId)).toEqual([]);
  });

  it("drops malformed entries and keeps the good ones", () => {
    const good = pendingRun();
    window.sessionStorage.setItem(
      PENDING_KEY,
      JSON.stringify([
        { userId: "user-1", payload: { runSessionId: "x" } },
        { payload: good.payload },
        "junk",
        null,
        good,
      ]),
    );

    expect(readPendingRuns(SESSION.userId)).toEqual([good]);
  });

  it("recovers by overwriting a corrupted queue", () => {
    const run = pendingRun();
    window.sessionStorage.setItem(PENDING_KEY, "{not json");

    cachePendingRun(run);

    expect(readPendingRuns(SESSION.userId)).toEqual([run]);
  });

  it("still returns normally when sessionStorage refuses a write", () => {
    vi.spyOn(Storage.prototype, "setItem").mockImplementation(() => {
      throw new DOMException("full", "QuotaExceededError");
    });
    vi.spyOn(console, "warn").mockImplementation(() => undefined);

    expect(() => cachePendingRun(pendingRun())).not.toThrow();
  });
});

describe("submitPendingRun", () => {
  beforeEach(() => saveSession(SESSION));

  const reward = (runId: string) => ({ runId, coinsAwarded: 95, newCoinBalance: 595, isNewBestScore: true });

  it.each([200, 201])("saves the run on a %i and clears it from the queue", async (status) => {
    const run = pendingRun();
    cachePendingRun(run);
    fetchMock.mockResolvedValue(reply(status, reward(run.payload.runSessionId)));

    const outcome = await submitPendingRun(run);

    expect(outcome).toEqual({ status: "saved", reward: reward(run.payload.runSessionId) });
    expect(readPendingRuns(SESSION.userId)).toEqual([]);
  });

  it("posts the result with the player's token", async () => {
    const run = pendingRun();
    fetchMock.mockResolvedValue(reply(200, reward(run.payload.runSessionId)));

    await submitPendingRun(run);

    const [url, init] = fetchMock.mock.calls[0];
    expect(url).toBe(`${API}/api/runs/complete`);
    expect(init?.method).toBe("POST");
    const headers = new Headers(init?.headers);
    expect(headers.get("Authorization")).toBe("Bearer test-token");
    expect(headers.get("Content-Type")).toBe("application/json");
    expect(JSON.parse(String(init?.body))).toEqual(run.payload);
  });

  it("treats 409 Conflict as already saved and clears the queue", async () => {
    const run = pendingRun();
    cachePendingRun(run);
    fetchMock.mockResolvedValue(reply(409, { title: "Run already completed" }));

    const outcome = await submitPendingRun(run);

    expect(outcome).toEqual({ status: "saved", reward: null });
    expect(readPendingRuns(SESSION.userId)).toEqual([]);
  });

  it.each([400, 422])("gives up on a %i and clears the queue", async (status) => {
    const run = pendingRun();
    cachePendingRun(run);
    fetchMock.mockResolvedValue(reply(status, { title: "Rejected" }));

    const outcome = await submitPendingRun(run);

    expect(outcome).toEqual({ status: "rejected" });
    expect(readPendingRuns(SESSION.userId)).toEqual([]);
  });

  it.each([500, 502, 503])("keeps the run queued after a %i", async (status) => {
    const run = pendingRun();
    cachePendingRun(run);
    fetchMock.mockResolvedValue(reply(status));

    const outcome = await submitPendingRun(run);

    expect(outcome).toEqual({ status: "pending" });
    expect(readPendingRuns(SESSION.userId)).toEqual([run]);
  });

  it("keeps the run queued when the network fails", async () => {
    const run = pendingRun();
    cachePendingRun(run);
    fetchMock.mockRejectedValue(new TypeError("Failed to fetch"));

    const outcome = await submitPendingRun(run);

    expect(outcome).toEqual({ status: "pending" });
    expect(readPendingRuns(SESSION.userId)).toEqual([run]);
  });

  it("keeps the run queued on a 401, which also ends the session", async () => {
    const run = pendingRun();
    cachePendingRun(run);
    fetchMock.mockResolvedValue(reply(401));

    const outcome = await submitPendingRun(run);

    expect(outcome).toEqual({ status: "pending" });
    expect(readPendingRuns(SESSION.userId)).toEqual([run]);
    expect(getSession()).toBeNull();
  });

  it("saves a run whose reward body is unreadable, without a reward", async () => {
    const run = pendingRun();
    fetchMock.mockResolvedValue(new Response("not json", { status: 200 }));

    expect(await submitPendingRun(run)).toEqual({ status: "saved", reward: null });
  });

  it("never posts one player's run with another player's token", async () => {
    const run = pendingRun("someone-else");
    cachePendingRun(run);

    const outcome = await submitPendingRun(run);

    expect(outcome).toEqual({ status: "pending" });
    expect(fetchMock).not.toHaveBeenCalled();
    expect(readPendingRuns("someone-else")).toEqual([run]);
  });

  it("sends a run once when it is submitted twice at the same time", async () => {
    const run = pendingRun();
    fetchMock.mockImplementation(async () => reply(200, reward(run.payload.runSessionId)));

    const [first, second] = await Promise.all([submitPendingRun(run), submitPendingRun(run)]);

    expect(fetchMock).toHaveBeenCalledTimes(1);
    expect(first).toEqual(second);
  });
});

describe("startRun", () => {
  const started = {
    runSessionId: "8f3c2e1a-6b4d-4c9a-9e12-3a7b5d8c1f04",
    mode: "daily",
    seed: 20261217,
    dailySeedId: "5b0c7a92-1f3e-4d68-a4b1-9c2e6f8d0a37",
  };

  it("posts the mode as JSON with the player's token", async () => {
    saveSession(SESSION);
    fetchMock.mockResolvedValue(reply(201, started));
    const controller = new AbortController();

    await startRun("daily", controller.signal);

    const [url, init] = fetchMock.mock.calls[0];
    expect(url).toBe(`${API}/api/runs/start`);
    expect(init?.method).toBe("POST");
    expect(init?.body).toBe('{"mode":"daily"}');
    expect(init?.signal).toBe(controller.signal);
    const headers = new Headers(init?.headers);
    expect(headers.get("Content-Type")).toBe("application/json");
    expect(headers.get("Authorization")).toBe("Bearer test-token");
  });

  it("sends no token when nobody is signed in", async () => {
    fetchMock.mockResolvedValue(reply(201, started));

    await startRun("standard");

    expect(new Headers(fetchMock.mock.calls[0][1]?.headers).has("Authorization")).toBe(false);
  });

  it("returns the daily run with its seed", async () => {
    fetchMock.mockResolvedValue(reply(201, started));

    expect(await startRun("daily")).toEqual({
      runSessionId: started.runSessionId,
      mode: "daily",
      seed: 20261217,
      dailySeedId: started.dailySeedId,
    });
  });

  it("returns a standard run with a null seed and daily seed id", async () => {
    fetchMock.mockResolvedValue(
      reply(201, { runSessionId: started.runSessionId, mode: "standard", seed: null, dailySeedId: null }),
    );

    expect(await startRun("standard")).toEqual({
      runSessionId: started.runSessionId,
      mode: "standard",
      seed: null,
      dailySeedId: null,
    });
  });

  it("turns a seed of the wrong type into null", async () => {
    fetchMock.mockResolvedValue(reply(201, { runSessionId: started.runSessionId, seed: "20261217", dailySeedId: 5 }));

    expect(await startRun("daily")).toMatchObject({ seed: null, dailySeedId: null });
  });

  it.each([400, 401, 403, 404, 500, 503])("throws a descriptive ApiError on a %i", async (status) => {
    fetchMock.mockResolvedValue(reply(status, { title: "No" }));

    const error = await startRun("daily").catch((cause: unknown) => cause);

    expect(error).toBeInstanceOf(ApiError);
    expect(error).toMatchObject({ status, message: `Couldn't start a run session (HTTP ${status}).` });
  });

  it("ends the session when the server answers 401", async () => {
    saveSession(SESSION);
    fetchMock.mockResolvedValue(reply(401));

    await expect(startRun("standard")).rejects.toBeInstanceOf(ApiError);

    expect(getSession()).toBeNull();
  });

  it.each([{}, { runSessionId: "" }, { runSessionId: 5 }, null, "text"])(
    "throws on an unexpected body %j",
    async (body) => {
      fetchMock.mockResolvedValue(reply(201, body));

      await expect(startRun("standard")).rejects.toThrow("Unexpected run session response.");
    },
  );

  it("throws on a body that is not JSON", async () => {
    fetchMock.mockResolvedValue(new Response("<html>", { status: 201 }));

    await expect(startRun("standard")).rejects.toThrow("Unexpected run session response.");
  });

  it("lets a network failure through", async () => {
    fetchMock.mockRejectedValue(new TypeError("Failed to fetch"));

    await expect(startRun("standard")).rejects.toThrow("Failed to fetch");
  });
});
