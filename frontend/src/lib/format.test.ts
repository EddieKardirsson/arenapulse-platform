import { afterEach, describe, expect, it } from "vitest";
import { formatDailyBadge, formatShortDate, formatSurvival, formatUtcDate, formatUtcTime } from "@/lib/format";

describe("formatSurvival", () => {
  it.each([
    [0, "00:00"],
    [1, "00:01"],
    [59, "00:59"],
    [60, "01:00"],
    [75, "01:15"],
    [122, "02:02"],
    [180, "03:00"],
    [185, "03:05"],
    [3599, "59:59"],
    [3600, "60:00"],
  ])("formats %i seconds as %s", (seconds, expected) => {
    expect(formatSurvival(seconds)).toBe(expected);
  });

  it("drops the fraction instead of rounding up", () => {
    expect(formatSurvival(59.9)).toBe("00:59");
    expect(formatSurvival(119.99)).toBe("01:59");
  });
});

describe("UTC challenge formatting", () => {
  const originalZone = process.env.TZ;

  afterEach(() => {
    if (originalZone === undefined) delete process.env.TZ;
    else process.env.TZ = originalZone;
  });

  it.each([
    ["2026-12-17", "Dec 17, 2026"],
    ["2026-01-01", "Jan 1, 2026"],
    ["2026-12-31", "Dec 31, 2026"],
    ["2028-02-29", "Feb 29, 2028"],
  ])("formats the challenge date %s as %s", (date, expected) => {
    expect(formatUtcDate(date)).toBe(expected);
  });

  it.each([
    ["2026-12-18T00:00:00Z", "00:00 UTC"],
    ["2026-12-17T23:59:59Z", "23:59 UTC"],
    ["2026-12-18T00:00:00.000Z", "00:00 UTC"],
    ["2026-12-18T00:00:00+01:00", "23:00 UTC"],
    ["2026-12-17T12:05:00Z", "12:05 UTC"],
  ])("formats %s as %s", (timestamp, expected) => {
    expect(formatUtcTime(timestamp)).toBe(expected);
  });

  it("never shows midnight as 24:00", () => {
    expect(formatUtcTime("2026-12-18T00:00:00Z")).not.toContain("24");
  });

  // A viewer far east or west of Greenwich would see the neighbouring day if the zone leaked in.
  it.each(["Pacific/Kiritimati", "Pacific/Pago_Pago", "America/Los_Angeles", "Asia/Kolkata"])(
    "gives the same UTC date and time for a viewer in %s",
    (zone) => {
      process.env.TZ = zone;

      expect(formatUtcDate("2026-12-17")).toBe("Dec 17, 2026");
      expect(formatUtcTime("2026-12-18T00:00:00Z")).toBe("00:00 UTC");
      expect(formatUtcTime("2026-12-17T23:59:00Z")).toBe("23:59 UTC");
    },
  );

  it("formats a daily badge with the plain seed", () => {
    expect(formatDailyBadge(20261217)).toBe("Daily Challenge · Seed 20261217");
  });
});

describe("formatShortDate", () => {
  it("formats an ISO timestamp as a short US date", () => {
    // Noon UTC is the same calendar day for every viewer within 11 hours of Greenwich.
    expect(formatShortDate("2026-12-16T12:00:00Z")).toBe("Dec 16, 2026");
  });
});
