import { fireEvent, render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { ComponentProps } from "react";
import { afterEach, describe, expect, it, vi } from "vitest";
import RunSummaryOverlay from "@/components/game/RunSummaryOverlay";
import type { RunResultPayload } from "@/types/game-bridge";

type Props = ComponentProps<typeof RunSummaryOverlay>;
type PlayerProps = Extract<Props, { variant: "player" }>;
type GuestProps = Extract<Props, { variant: "guest" }>;

const RESULT: RunResultPayload = {
  runSessionId: "8f3c2e1a-6b4d-4c9a-9e12-3a7b5d8c1f04",
  survived: true,
  durationSeconds: 122,
  enemiesDefeated: 1_210,
  coinsEarned: 95,
  score: 11_400,
  finalLevel: 11,
  weaponUsedCode: "weapon_pulse_blaster",
  completedAtUtc: "2026-12-17T10:00:00Z",
};

const saved = (isNewBestScore: boolean): PlayerProps["submission"] => ({
  status: "saved",
  reward: { runId: RESULT.runSessionId, coinsAwarded: 95, newCoinBalance: 595, isNewBestScore },
});

function renderPlayer(overrides: Partial<Omit<PlayerProps, "variant">> = {}) {
  const props = {
    variant: "player",
    result: RESULT,
    mode: "standard",
    submission: saved(true),
    startState: "idle",
    onPlayAgain: vi.fn(),
    onRetrySync: vi.fn(),
    onDismiss: vi.fn(),
    ...overrides,
  } satisfies PlayerProps;
  render(<RunSummaryOverlay {...props} />);
  return props;
}

function renderGuest(overrides: Partial<Omit<GuestProps, "variant">> = {}) {
  const props = {
    variant: "guest",
    result: RESULT,
    isSignedIn: false,
    onPlayAgain: vi.fn(),
    onDismiss: vi.fn(),
    ...overrides,
  } satisfies GuestProps;
  render(<RunSummaryOverlay {...props} />);
  return props;
}

const stat = (label: string) => screen.getByText(label).closest("div");

afterEach(() => vi.restoreAllMocks());

describe("RunSummaryOverlay · player variant", () => {
  it("shows a victory with the run's telemetry", () => {
    renderPlayer();

    expect(screen.getByRole("dialog", { name: "VICTORY" })).toHaveAttribute("aria-modal", "true");
    expect(stat("Survival Time")).toHaveTextContent("02:02");
    expect(stat("Score")).toHaveTextContent("11,400");
    expect(stat("Enemies Defeated")).toHaveTextContent("1,210");
    expect(stat("Level Reached")).toHaveTextContent("11");
    expect(stat("Weapon")).toHaveTextContent("Pulse Blaster");
  });

  it("shows a defeat", () => {
    renderPlayer({ result: { ...RESULT, survived: false } });

    expect(screen.getByRole("dialog", { name: "DEFEAT" })).toBeInTheDocument();
  });

  it("falls back to the weapon code when the name is unknown", () => {
    renderPlayer({ result: { ...RESULT, weaponUsedCode: "weapon_unknown" } });

    expect(stat("Weapon")).toHaveTextContent("weapon_unknown");
  });

  it("celebrates a new best standard score, without a daily badge", () => {
    renderPlayer({ mode: "standard", submission: saved(true) });

    expect(screen.getByText("New Best Score")).toBeInTheDocument();
    expect(screen.queryByText("New Best Daily Score")).not.toBeInTheDocument();
    expect(screen.queryByText(/Daily Challenge/)).not.toBeInTheDocument();
  });

  it("leaves out the new-best label when the score is not a record", () => {
    renderPlayer({ submission: saved(false) });

    expect(screen.queryByText(/New Best/)).not.toBeInTheDocument();
  });

  it("shows the credited coins and the new balance once saved", () => {
    renderPlayer();

    expect(screen.getByText("+95 Coins")).toBeInTheDocument();
    expect(screen.getByText("Balance: 595 Coins")).toBeInTheDocument();
  });

  it("shows the daily badge with its seed and the daily record label", () => {
    renderPlayer({ mode: "daily", seed: 20261217, submission: saved(true) });

    expect(screen.getByText("Daily Challenge · Seed 20261217")).toBeInTheDocument();
    expect(screen.getByText("New Best Daily Score")).toBeInTheDocument();
    expect(screen.queryByText("New Best Score")).not.toBeInTheDocument();
  });

  it("shows a plain daily badge when the seed is unknown", () => {
    renderPlayer({ mode: "daily" });

    expect(screen.getByText("Daily Challenge")).toBeInTheDocument();
  });

  it("says a repeated result was already saved", () => {
    renderPlayer({ submission: { status: "saved", reward: null } });

    expect(screen.getByText("This run was already saved.")).toBeInTheDocument();
    expect(screen.getByText("+95 Coins earned")).toBeInTheDocument();
  });

  it("shows that the run is syncing, with no retry", () => {
    renderPlayer({ submission: { status: "saving" } });

    expect(screen.getByText("Syncing run rewards…")).toBeInTheDocument();
    expect(screen.getByText("+95 Coins earned")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Retry Sync" })).not.toBeInTheDocument();
  });

  it("queues an unsynced run and fires onRetrySync from Retry Sync", async () => {
    const props = renderPlayer({ submission: { status: "pending" } });

    expect(screen.getByText("Queued for sync.")).toBeInTheDocument();
    await userEvent.click(screen.getByRole("button", { name: "Retry Sync" }));

    expect(props.onRetrySync).toHaveBeenCalledTimes(1);
  });

  it("explains a rejected run and offers no retry", () => {
    renderPlayer({ submission: { status: "rejected" } });

    expect(screen.getByText("The server rejected this run, so no coins were credited.")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Retry Sync" })).not.toBeInTheDocument();
    expect(screen.queryByText(/New Best/)).not.toBeInTheDocument();
  });

  it("links back to the hub and never offers an account", () => {
    renderPlayer();

    expect(screen.getByRole("link", { name: "Return to Hub" })).toHaveAttribute("href", "/hub");
    expect(screen.queryByText(/Create Account/)).not.toBeInTheDocument();
    expect(screen.queryByText("Unranked Guest Trial")).not.toBeInTheDocument();
  });

  it("fires onPlayAgain from Play Again", async () => {
    const props = renderPlayer();

    await userEvent.click(screen.getByRole("button", { name: "Play Again" }));

    expect(props.onPlayAgain).toHaveBeenCalledTimes(1);
  });

  it("shows Starting run… and ignores clicks while the new run is opening", async () => {
    const props = renderPlayer({ startState: "starting" });
    const button = screen.getByRole("button", { name: "Starting run…" });

    expect(button).toHaveAttribute("aria-disabled", "true");
    await userEvent.click(button);

    expect(props.onPlayAgain).not.toHaveBeenCalled();
  });

  it("reports a failed start", () => {
    renderPlayer({ startState: "failed" });

    expect(screen.getByRole("alert")).toHaveTextContent("Couldn't start a new run. Try again.");
  });
});

describe("RunSummaryOverlay · guest variant", () => {
  it("shows the telemetry, with coins labelled as not saved", () => {
    renderGuest();

    expect(screen.getByRole("dialog", { name: "VICTORY" })).toBeInTheDocument();
    expect(stat("Survival Time")).toHaveTextContent("02:02");
    expect(stat("Score")).toHaveTextContent("11,400");
    expect(stat("Enemies Defeated")).toHaveTextContent("1,210");
    expect(stat("Level Reached")).toHaveTextContent("11");
    expect(stat("Weapon")).toHaveTextContent("Pulse Blaster");
    expect(stat("Coins (not saved)")).toHaveTextContent("95");
  });

  it("shows a defeat", () => {
    renderGuest({ result: { ...RESULT, survived: false } });

    expect(screen.getByRole("dialog", { name: "DEFEAT" })).toBeInTheDocument();
  });

  it("replaces the rewards with the unranked notice", () => {
    renderGuest();

    expect(screen.getByText("Unranked Guest Trial")).toBeInTheDocument();
    expect(screen.getByText(/Runs, coins, and leaderboard ranks aren't saved\./)).toBeInTheDocument();
    expect(screen.queryByText(/New Best/)).not.toBeInTheDocument();
    expect(screen.queryByText(/Balance:/)).not.toBeInTheDocument();
    expect(screen.queryByText(/Coins earned/)).not.toBeInTheDocument();
    expect(screen.queryByText(/\+95 Coins/)).not.toBeInTheDocument();
    expect(screen.queryByText(/Syncing|Queued for sync|rejected/)).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Retry Sync" })).not.toBeInTheDocument();
    expect(screen.queryByText(/Daily Challenge/)).not.toBeInTheDocument();
  });

  it("offers a signed-out guest an account and a way home", () => {
    renderGuest({ isSignedIn: false });

    expect(screen.getByText(/Create an account to keep progress from future runs/)).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Create Account to Save Progress" })).toHaveAttribute(
      "href",
      "/register",
    );
    expect(screen.getByRole("link", { name: "Back to Home" })).toHaveAttribute("href", "/");
    expect(screen.queryByRole("link", { name: "Return to Hub" })).not.toBeInTheDocument();
  });

  it("sends a signed-in guest to the hub, without the account prompt", () => {
    renderGuest({ isSignedIn: true });

    expect(screen.getByText(/Start a run from the Hub to keep progress\./)).toBeInTheDocument();
    expect(screen.queryByText(/Create an account/)).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Create Account to Save Progress" })).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Back to Home" })).not.toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Return to Hub" })).toHaveAttribute("href", "/hub");
  });

  it("has a Play Again that is enabled at once and focused on open", () => {
    renderGuest();
    const button = screen.getByRole("button", { name: "Play Again" });

    expect(button).not.toHaveAttribute("aria-disabled", "true");
    expect(button).toHaveFocus();
    expect(screen.queryByText("Starting run…")).not.toBeInTheDocument();
  });

  it("fires onPlayAgain every time Play Again is pressed", async () => {
    const props = renderGuest();
    const button = screen.getByRole("button", { name: "Play Again" });

    await userEvent.click(button);
    await userEvent.click(button);

    expect(props.onPlayAgain).toHaveBeenCalledTimes(2);
  });

  it("fires onDismiss on Escape", async () => {
    const props = renderGuest();

    await userEvent.keyboard("{Escape}");

    expect(props.onDismiss).toHaveBeenCalledTimes(1);
    expect(props.onPlayAgain).not.toHaveBeenCalled();
  });
});

describe("RunSummaryOverlay · both variants", () => {
  it.each(["player", "guest"] as const)("keeps dialog keys from reaching Unity on the window (%s)", (variant) => {
    if (variant === "player") renderPlayer();
    else renderGuest();
    const onWindowKey = vi.fn();
    window.addEventListener("keydown", onWindowKey);

    for (const key of ["Escape", "Enter", " ", "Tab"]) {
      fireEvent.keyDown(screen.getByRole("dialog"), { key });
    }
    fireEvent.keyDown(screen.getByRole("dialog"), { key: "w" });

    window.removeEventListener("keydown", onWindowKey);
    // Only the movement key may pass through.
    expect(onWindowKey).toHaveBeenCalledTimes(1);
    expect(onWindowKey.mock.calls[0][0]).toMatchObject({ key: "w" });
  });

  it("keeps Tab focus inside the dialog, wrapping at both ends", async () => {
    renderGuest({ isSignedIn: false });
    const playAgain = screen.getByRole("button", { name: "Play Again" });
    const back = screen.getByRole("link", { name: "Back to Home" });

    back.focus();
    await userEvent.tab();
    expect(playAgain).toHaveFocus();

    await userEvent.tab({ shift: true });
    expect(back).toHaveFocus();
  });

  it("names the dialog by its heading", () => {
    renderGuest();

    const dialog = screen.getByRole("dialog");
    expect(dialog).toHaveAccessibleName("VICTORY");
  });
});
