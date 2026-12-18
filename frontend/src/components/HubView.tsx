"use client";

import { CalendarDays, Coins, Crosshair, Play, Repeat, Skull, Swords, Timer, Zap } from "lucide-react";
import Link from "next/link";
import { ResourceStatus, useApiResource } from "@/components/ApiResource";
import LeaderboardTable from "@/components/LeaderboardTable";
import { getDailyChallenge } from "@/lib/dailyChallengeApi";
import { formatSurvival, formatUtcDate, formatUtcTime } from "@/lib/format";
import { getLeaderboard } from "@/lib/leaderboardApi";
import { getArmory, getProfile, MAX_EQUIPPED_PERKS } from "@/lib/playerApi";

// The profile only carries item codes; the armory supplies their display names.
async function loadHub(signal: AbortSignal) {
  const [profile, armory] = await Promise.all([getProfile(signal), getArmory(signal)]);
  const names = new Map(armory.items.map((item) => [item.code, item.name]));
  return { profile, names };
}

const loadTopFive = (signal: AbortSignal) => getLeaderboard({ limit: 5 }, signal);

export default function HubView() {
  const { data, error, retry } = useApiResource(loadHub);

  return (
    <>
      <h1 className="font-display text-3xl font-bold">Hub</h1>
      {data ? <HubContent {...data} /> : <ResourceStatus error={error} onRetry={retry} label="Loading your profile…" />}
      <DailyChallengeCard />
      <TopFive />
    </>
  );
}

// Loads on its own too. The play button works even if the details don't load.
function DailyChallengeCard() {
  const { data, error, retry } = useApiResource(getDailyChallenge);

  return (
    <section aria-labelledby="daily-heading" className="mt-6 rounded-sm border border-pulse bg-deck p-6">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h2 id="daily-heading" className="flex items-center gap-2 font-display text-xl font-bold">
          <CalendarDays aria-hidden="true" className="size-5 text-pulse" />
          Daily Challenge
        </h2>
        <Link href="/leaderboard?mode=daily" className="font-semibold text-arc hover:underline">
          View Daily Leaderboard →
        </Link>
      </div>
      {data ? (
        <dl className="mt-4 flex flex-wrap gap-x-8 gap-y-2">
          <div>
            <dt className="text-sm text-haze">Date (UTC)</dt>
            <dd className="font-display font-semibold">{formatUtcDate(data.date)}</dd>
          </div>
          <div>
            <dt className="text-sm text-haze">Seed</dt>
            <dd className="font-display font-semibold tabular-nums">{data.seed}</dd>
          </div>
          <div>
            <dt className="text-sm text-haze">Resets</dt>
            <dd className="font-display font-semibold tabular-nums">{formatUtcTime(data.nextResetAtUtc)}</dd>
          </div>
        </dl>
      ) : (
        <ResourceStatus error={error} onRetry={retry} label="Loading today's challenge…" />
      )}
      <Link href="/play?mode=daily" className="btn btn-primary mt-5 gap-2 px-8">
        <Play aria-hidden="true" className="size-5" />
        Play Daily Challenge
      </Link>
    </section>
  );
}

// Loads on its own, so a leaderboard failure never blocks the rest of the hub.
function TopFive() {
  const { data, error, retry } = useApiResource(loadTopFive);

  return (
    <section aria-labelledby="top-five-heading" className="mt-6 rounded-sm border border-rail bg-deck p-6">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h2 id="top-five-heading" className="font-display text-xl font-bold">
          Global Top 5
        </h2>
        <Link href="/leaderboard" className="font-semibold text-arc hover:underline">
          View Full Leaderboard →
        </Link>
      </div>
      {!data && <ResourceStatus error={error} onRetry={retry} label="Loading the top runs…" />}
      {data && data.entries.length === 0 && (
        <p className="mt-4 text-haze">No validated runs recorded yet — enter the Arena to claim #1!</p>
      )}
      {data && data.entries.length > 0 && (
        <div className="mt-4">
          <LeaderboardTable entries={data.entries} caption="Global top 5 runs" compact />
        </div>
      )}
    </section>
  );
}

function HubContent({ profile, names }: Readonly<Awaited<ReturnType<typeof loadHub>>>) {
  const stats = [
    { label: "Coin Balance", value: profile.coinBalance.toLocaleString("en-US"), icon: Coins },
    { label: "Total Runs", value: profile.totalRuns.toLocaleString("en-US"), icon: Repeat },
    { label: "Total Kills", value: profile.totalKills.toLocaleString("en-US"), icon: Skull },
    { label: "Best Survival", value: formatSurvival(profile.bestSurvivalSeconds), icon: Timer },
  ];
  const nameOf = (code: string) => names.get(code) ?? code;
  const perkSlots = Array.from({ length: MAX_EQUIPPED_PERKS }, (_, index) => profile.equippedPerkCodes[index]);

  return (
    <>
      <p className="mt-2 text-haze">Welcome back, {profile.username}.</p>

      <dl className="mt-8 grid grid-cols-2 gap-4 lg:grid-cols-4">
        {stats.map(({ label, value, icon: Icon }) => (
          <div key={label} className="rounded-sm border border-rail border-t-2 border-t-arc bg-deck p-5">
            <dt className="flex items-center gap-2 text-sm font-medium text-haze">
              <Icon className="size-4 shrink-0 text-arc" />
              {label}
            </dt>
            <dd className="mt-3 font-display text-3xl font-bold tabular-nums">{value}</dd>
          </div>
        ))}
      </dl>

      <section aria-labelledby="loadout-heading" className="mt-6 rounded-sm border border-rail bg-deck p-6">
        <h2 id="loadout-heading" className="font-display text-xl font-bold">
          Active Loadout
        </h2>
        <ul className="mt-4 grid gap-3 sm:grid-cols-3">
          <li className="flex items-center gap-3 rounded-sm border border-pulse p-4">
            <Crosshair className="size-6 shrink-0 text-pulse" />
            <p>
              <span className="block text-sm text-haze">Primary weapon</span>
              <span className="font-display font-semibold">
                {profile.equippedWeaponCode ? nameOf(profile.equippedWeaponCode) : "None equipped"}
              </span>
            </p>
          </li>
          {perkSlots.map((code, index) => (
            <li
              key={code ?? `empty-${index}`}
              className={`flex items-center gap-3 rounded-sm border p-4 ${code ? "border-arc" : "border-dashed border-edge"}`}
            >
              <Zap className={`size-6 shrink-0 ${code ? "text-arc" : "text-haze"}`} />
              <p>
                <span className="block text-sm text-haze">Perk slot {index + 1}</span>
                <span className={`font-display font-semibold ${code ? "" : "text-haze"}`}>
                  {code ? nameOf(code) : "Empty"}
                </span>
              </p>
            </li>
          ))}
        </ul>
      </section>

      <div className="mt-8 flex flex-wrap gap-4">
        <Link href="/play" className="btn btn-primary gap-2 px-10">
          <Play className="size-5" />
          Enter arena
        </Link>
        <Link href="/armory" className="btn btn-secondary gap-2">
          <Swords className="size-5" />
          Open armory
        </Link>
      </div>
    </>
  );
}
