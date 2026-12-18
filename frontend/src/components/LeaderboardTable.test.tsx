import { render, screen, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import LeaderboardTable from "@/components/LeaderboardTable";
import type { LeaderboardEntry } from "@/lib/leaderboardApi";

const auth = vi.hoisted(() => ({ user: null as { userId: string } | null }));
vi.mock("@/context/AuthContext", () => ({ useAuth: () => ({ user: auth.user }) }));

const entry = (rank: number, overrides: Partial<LeaderboardEntry> = {}): LeaderboardEntry => ({
  rank,
  runId: `run-${rank}`,
  userId: `user-${rank}`,
  displayName: `Pilot_0${rank}`,
  score: 20_000 - rank * 1_000,
  kills: 300 - rank,
  survivalSeconds: 185 - rank * 10,
  victory: rank % 2 === 1,
  completedAt: "2026-12-16T12:00:00Z",
  ...overrides,
});

const ENTRIES = [entry(1), entry(2), entry(3), entry(4)];
const CAPTION = "Top runs";

const rowOf = (name: string) => screen.getByRole("row", { name: new RegExp(name) });

beforeEach(() => {
  auth.user = null;
});

describe("LeaderboardTable", () => {
  it("renders one ranked row per entry under a named table", () => {
    render(<LeaderboardTable entries={ENTRIES} caption={CAPTION} />);

    expect(screen.getByRole("table", { name: CAPTION })).toBeInTheDocument();
    expect(screen.getByRole("region", { name: CAPTION })).toBeInTheDocument();
    const rows = screen.getAllByRole("row");
    expect(rows).toHaveLength(ENTRIES.length + 1);
    expect(within(rows[1]).getByText("#1")).toBeInTheDocument();
    expect(within(rows[4]).getByText("#4")).toBeInTheDocument();
  });

  it("shows each run's pilot, score, kills, time, outcome and date", () => {
    render(<LeaderboardTable entries={ENTRIES} caption={CAPTION} />);

    const first = within(rowOf("Pilot_01"));
    expect(first.getByText("19,000")).toBeInTheDocument();
    expect(first.getByText("299")).toBeInTheDocument();
    expect(first.getByText("02:55")).toBeInTheDocument();
    expect(first.getByText("Victory")).toBeInTheDocument();
    expect(first.getByText("Dec 16, 2026")).toBeInTheDocument();
    expect(within(rowOf("Pilot_02")).getByText("Defeat")).toBeInTheDocument();
  });

  it("lists the columns with scoped headers", () => {
    render(<LeaderboardTable entries={ENTRIES} caption={CAPTION} />);

    expect(screen.getAllByRole("columnheader").map((header) => header.textContent)).toEqual([
      "Rank",
      "Pilot",
      "Score",
      "Kills",
      "Time",
      "Outcome",
      "Date",
    ]);
    expect(screen.getByRole("rowheader", { name: "Pilot_01" })).toBeInTheDocument();
  });

  it("leaves out the kills and date columns when compact", () => {
    render(<LeaderboardTable entries={ENTRIES} caption={CAPTION} compact />);

    expect(screen.getAllByRole("columnheader").map((header) => header.textContent)).toEqual([
      "Rank",
      "Pilot",
      "Score",
      "Time",
      "Outcome",
    ]);
    expect(screen.queryByText("Dec 16, 2026")).not.toBeInTheDocument();
    expect(screen.queryByText("299")).not.toBeInTheDocument();
  });

  it("renders an empty table without rows when there are no entries", () => {
    render(<LeaderboardTable entries={[]} caption={CAPTION} />);

    expect(screen.getByRole("table", { name: CAPTION })).toBeInTheDocument();
    expect(screen.getAllByRole("row")).toHaveLength(1);
    expect(screen.queryByText(/^#\d+$/)).not.toBeInTheDocument();
  });

  it("makes the scrollable region keyboard focusable", () => {
    render(<LeaderboardTable entries={ENTRIES} caption={CAPTION} />);

    expect(screen.getByRole("region", { name: CAPTION })).toHaveAttribute("tabindex", "0");
  });

  it("marks only the signed-in player's row with You", () => {
    auth.user = { userId: "user-2" };
    render(<LeaderboardTable entries={ENTRIES} caption={CAPTION} />);

    expect(screen.getAllByText("You")).toHaveLength(1);
    expect(within(rowOf("Pilot_02")).getByText("You")).toBeInTheDocument();
    expect(within(rowOf("Pilot_01")).queryByText("You")).not.toBeInTheDocument();
    expect(within(rowOf("Pilot_03")).queryByText("You")).not.toBeInTheDocument();
  });

  it("marks every run of the signed-in player, since one player can hold several places", () => {
    auth.user = { userId: "user-1" };
    render(<LeaderboardTable entries={[entry(1), entry(2, { userId: "user-1" }), entry(3)]} caption={CAPTION} />);

    expect(screen.getAllByText("You")).toHaveLength(2);
  });

  it("marks nobody when signed out", () => {
    render(<LeaderboardTable entries={ENTRIES} caption={CAPTION} />);

    expect(screen.queryByText("You")).not.toBeInTheDocument();
  });

  it("marks nobody when the signed-in player has no run on the board", () => {
    auth.user = { userId: "user-99" };
    render(<LeaderboardTable entries={ENTRIES} caption={CAPTION} />);

    expect(screen.queryByText("You")).not.toBeInTheDocument();
  });

  it("still marks the signed-in player's row in compact mode", () => {
    auth.user = { userId: "user-3" };
    render(<LeaderboardTable entries={ENTRIES} caption={CAPTION} compact />);

    expect(within(rowOf("Pilot_03")).getByText("You")).toBeInTheDocument();
  });
});
