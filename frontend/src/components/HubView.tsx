"use client";

import { Coins, Crosshair, Play, Repeat, Skull, Swords, Timer, Zap } from "lucide-react";
import Link from "next/link";
import { ResourceStatus, useApiResource } from "@/components/ApiResource";
import { getArmory, getProfile, MAX_EQUIPPED_PERKS } from "@/lib/playerApi";

// The profile only carries item codes; the armory supplies their display names.
async function loadHub(signal: AbortSignal) {
  const [profile, armory] = await Promise.all([getProfile(signal), getArmory(signal)]);
  const names = new Map(armory.items.map((item) => [item.code, item.name]));
  return { profile, names };
}

function formatSurvival(totalSeconds: number): string {
  const minutes = Math.floor(totalSeconds / 60);
  const seconds = totalSeconds % 60;
  return `${String(minutes).padStart(2, "0")}:${String(seconds).padStart(2, "0")}`;
}

export default function HubView() {
  const { data, error, retry } = useApiResource(loadHub);

  return (
    <>
      <h1 className="font-display text-3xl font-bold">Hub</h1>
      {data ? <HubContent {...data} /> : <ResourceStatus error={error} onRetry={retry} label="Loading your profile…" />}
    </>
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
