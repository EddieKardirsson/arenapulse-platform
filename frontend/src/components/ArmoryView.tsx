"use client";

import { Check, Coins, Crosshair, Lock, TriangleAlert, X, Zap } from "lucide-react";
import { useRef, useState } from "react";
import { ResourceStatus, useApiResource } from "@/components/ApiResource";
import {
  equipItem,
  getArmory,
  MAX_EQUIPPED_PERKS,
  unlockItem,
  type ArmoryItemDto,
  type ArmoryResponse,
  type ItemCategory,
} from "@/lib/playerApi";

const SECTIONS: ReadonlyArray<{ category: ItemCategory; title: string }> = [
  { category: "Weapon", title: "Weapons" },
  { category: "Perk", title: "Perks" },
];

export default function ArmoryView() {
  const { data, setData, error, retry } = useApiResource(getArmory);
  const [actionError, setActionError] = useState<string | null>(null);
  const [announcement, setAnnouncement] = useState("");
  const [pendingCode, setPendingCode] = useState<string | null>(null);
  const inFlight = useRef(false);

  async function run(code: string, action: () => Promise<ArmoryResponse>, successMessage: string) {
    if (inFlight.current) return;
    inFlight.current = true;
    setPendingCode(code);
    setActionError(null);
    setAnnouncement("");
    try {
      setData(await action());
      setAnnouncement(successMessage);
    } catch (cause) {
      setActionError(cause instanceof Error ? cause.message : "Something went wrong.");
      // The screen may be stale (e.g. changed in another tab), so resync it.
      await getArmory().then(setData, () => undefined);
    } finally {
      inFlight.current = false;
      setPendingCode(null);
    }
  }

  if (!data) {
    return (
      <>
        <h1 className="font-display text-3xl font-bold">Armory</h1>
        <ResourceStatus error={error} onRetry={retry} label="Loading the armory…" />
      </>
    );
  }

  const equippedCount = (category: ItemCategory) =>
    data.items.filter((item) => item.category === category && item.isEquipped).length;
  const perkSlotsFull = equippedCount("Perk") >= MAX_EQUIPPED_PERKS;

  return (
    <>
      <div className="flex flex-wrap items-center justify-between gap-4">
        <h1 className="font-display text-3xl font-bold">Armory</h1>
        <p className="flex items-center gap-2 rounded-sm border border-arc bg-deck px-4 py-2">
          <Coins className="size-5 text-arc" />
          <span className="font-display text-xl font-bold tabular-nums">{data.coinBalance.toLocaleString("en-US")}</span>
          <span className="text-haze">coins</span>
        </p>
      </div>

      <ul aria-label="Loadout slots" className="mt-4 flex flex-wrap gap-3 font-display font-semibold">
        <li className="rounded-sm border border-rail px-3 py-1">Weapon: {equippedCount("Weapon")}/1</li>
        <li className="rounded-sm border border-rail px-3 py-1">
          Perks: {equippedCount("Perk")}/{MAX_EQUIPPED_PERKS}
        </li>
      </ul>

      <p role="status" className="sr-only">
        {announcement}
      </p>

      <div role="alert" className="sticky top-4 z-10">
        {actionError && (
          <div className="mt-4 flex items-center gap-3 rounded-sm border border-hazard bg-deck px-4 py-3 text-hazard shadow-lg">
            <TriangleAlert className="size-5 shrink-0" />
            <p className="flex-1">{actionError}</p>
            <button
              type="button"
              onClick={() => setActionError(null)}
              className="cursor-pointer rounded-sm p-1 hover:text-frost"
              aria-label="Dismiss message"
            >
              <X className="size-5" />
            </button>
          </div>
        )}
      </div>

      {SECTIONS.map(({ category, title }) => (
        <section key={category} aria-labelledby={`${category}-heading`} className="mt-10">
          <h2 id={`${category}-heading`} className="font-display text-xl font-bold">
            {title}
          </h2>
          <ul className="mt-4 grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
            {data.items
              .filter((item) => item.category === category)
              .map((item) => (
                <ItemCard
                  key={item.id}
                  item={item}
                  coinBalance={data.coinBalance}
                  perkSlotsFull={perkSlotsFull}
                  pending={pendingCode === item.code}
                  busy={pendingCode !== null}
                  onUnlock={() =>
                    run(item.code, () => unlockItem({ code: item.code }), `${item.name} unlocked.`)
                  }
                  onEquip={(equip) =>
                    run(
                      item.code,
                      () => equipItem({ code: item.code, equip }),
                      `${item.name} ${equip ? "equipped" : "unequipped"}.`,
                    )
                  }
                />
              ))}
          </ul>
        </section>
      ))}
    </>
  );
}

interface ItemCardProps {
  item: ArmoryItemDto;
  coinBalance: number;
  perkSlotsFull: boolean;
  pending: boolean;
  busy: boolean;
  onUnlock: () => void;
  onEquip: (equip: boolean) => void;
}

function ItemCard({ item, coinBalance, perkSlotsFull, pending, busy, onUnlock, onEquip }: Readonly<ItemCardProps>) {
  const isWeapon = item.category === "Weapon";
  const Icon = isWeapon ? Crosshair : Zap;
  const hintId = `${item.code}-hint`;

  let action: { label: string; style: string; blocked: boolean; hint?: string; run: () => void };
  if (!item.isUnlocked) {
    const shortfall = item.coinCost - coinBalance;
    action = {
      label: `Unlock for ${item.coinCost}`,
      style: "btn-primary",
      blocked: shortfall > 0,
      hint: shortfall > 0 ? `You need ${shortfall} more coins.` : undefined,
      run: onUnlock,
    };
  } else if (item.isEquipped) {
    action = isWeapon
      ? { label: "Equipped", style: "btn-secondary", blocked: true, hint: "Equip another weapon to swap.", run: () => {} }
      : { label: "Unequip", style: "btn-secondary", blocked: false, run: () => onEquip(false) };
  } else {
    const full = !isWeapon && perkSlotsFull;
    action = {
      label: "Equip",
      style: "btn-primary",
      blocked: full,
      hint: full ? "Both perk slots are full." : undefined,
      run: () => onEquip(true),
    };
  }

  // aria-disabled rather than disabled: the button keeps keyboard focus and its hint stays reachable.
  const disabled = action.blocked || busy;

  const border = item.isEquipped ? "border-pulse" : item.isUnlocked ? "border-arc" : "border-rail";

  return (
    <li className={`flex flex-col rounded-sm border bg-deck p-5 ${border}`}>
      <div className="flex items-start justify-between gap-3">
        <Icon className={`size-7 ${item.isEquipped ? "text-pulse" : item.isUnlocked ? "text-arc" : "text-haze"}`} />
        <StateBadge item={item} />
      </div>
      <h3 className="mt-4 font-display text-lg font-bold">{item.name}</h3>
      <p className="mt-1 flex-1 text-haze">{item.description}</p>
      {!item.isUnlocked && (
        <p className="mt-4 flex items-center gap-2 font-display font-semibold tabular-nums">
          <Coins className="size-4 text-arc" />
          {item.coinCost} coins
        </p>
      )}
      <button
        type="button"
        aria-disabled={disabled}
        aria-describedby={action.hint ? hintId : undefined}
        onClick={() => {
          if (!disabled) action.run();
        }}
        className={`btn ${action.style} mt-4 w-full`}
      >
        {pending ? "Working…" : action.label}
        <span className="sr-only"> {item.name}</span>
      </button>
      {/* Reserved height keeps cards from jumping when a hint appears. */}
      <p id={hintId} className="mt-2 min-h-5 text-sm text-haze">
        {action.hint}
      </p>
    </li>
  );
}

function StateBadge({ item }: Readonly<{ item: ArmoryItemDto }>) {
  const base = "inline-flex items-center gap-1 rounded-sm px-2 py-1 font-display text-sm font-semibold";

  if (item.isEquipped) {
    return (
      <span className={`${base} bg-pulse text-void`}>
        <Check className="size-4" />
        Equipped
      </span>
    );
  }
  if (item.isUnlocked) return <span className={`${base} border border-arc text-arc`}>Owned</span>;
  return (
    <span className={`${base} border border-edge text-haze`}>
      <Lock className="size-4" />
      Locked
    </span>
  );
}
