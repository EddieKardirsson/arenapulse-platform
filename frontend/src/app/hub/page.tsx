import type { Metadata } from "next";
import AuthGuard from "@/components/AuthGuard";
import PlayerShell from "@/components/PlayerShell";

export const metadata: Metadata = { title: "Hub | ArenaPulse" };

export default function HubPage() {
  return (
    <AuthGuard>
      <PlayerShell>
        <h1 className="font-display text-3xl font-bold">Hub</h1>
        <p className="mt-3 max-w-prose text-haze">
          The arena isn&apos;t open yet. Your runs and best survival time will show up here.
        </p>
      </PlayerShell>
    </AuthGuard>
  );
}
