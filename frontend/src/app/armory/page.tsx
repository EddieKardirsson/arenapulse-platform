import type { Metadata } from "next";
import AuthGuard from "@/components/AuthGuard";
import PlayerShell from "@/components/PlayerShell";

export const metadata: Metadata = { title: "Armory | ArenaPulse" };

export default function ArmoryPage() {
  return (
    <AuthGuard>
      <PlayerShell>
        <h1 className="font-display text-3xl font-bold">Armory</h1>
        <p className="mt-3 max-w-prose text-haze">
          The armory isn&apos;t stocked yet. Your weapons and perks will show up here.
        </p>
      </PlayerShell>
    </AuthGuard>
  );
}
