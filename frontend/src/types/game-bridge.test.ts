import { describe, expect, it } from "vitest";
import { toPlayMode, toRunMode } from "@/types/game-bridge";

describe("toRunMode", () => {
  it.each(["daily", "Daily", "DAILY", "dAiLy"])("reads %s as daily", (value) => {
    expect(toRunMode(value)).toBe("daily");
  });

  it.each(["standard", "Standard", "guest", "GUEST", "endless", "daily ", " daily", "daily,standard", ""])(
    "reads %j as standard",
    (value) => {
      expect(toRunMode(value)).toBe("standard");
    },
  );

  it("reads a missing value as standard", () => {
    expect(toRunMode(undefined)).toBe("standard");
    expect(toRunMode(null)).toBe("standard");
  });

  it.each([[["daily"]], [["daily", "daily"]], [["standard", "daily"]], [[]]])(
    "reads the repeated parameter %j as standard",
    (value) => {
      expect(toRunMode(value)).toBe("standard");
    },
  );
});

describe("toPlayMode", () => {
  it.each(["guest", "Guest", "GUEST", "gUeSt"])("reads %s as guest", (value) => {
    expect(toPlayMode(value)).toBe("guest");
  });

  it.each(["daily", "Daily", "DAILY"])("reads %s as daily", (value) => {
    expect(toPlayMode(value)).toBe("daily");
  });

  it.each(["standard", "Standard", "endless", "guest ", " guest", "guests", ""])("reads %j as standard", (value) => {
    expect(toPlayMode(value)).toBe("standard");
  });

  it("reads a missing value as standard", () => {
    expect(toPlayMode(undefined)).toBe("standard");
    expect(toPlayMode(null)).toBe("standard");
  });

  // The proxy lets a signed-out visitor in only for exactly one `mode=guest`, so the page must agree.
  it.each([
    [["guest", "daily"]],
    [["daily", "guest"]],
    [["guest", "guest"]],
    [["guest"]],
    [["daily"]],
    [[]],
  ])("reads the repeated parameter %j as standard", (value) => {
    expect(toPlayMode(value)).toBe("standard");
  });
});
