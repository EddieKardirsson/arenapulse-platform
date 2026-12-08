import type { Metadata } from "next";
import AuthGuard from "@/components/AuthGuard";
import HubView from "@/components/HubView";
import PlayerShell from "@/components/PlayerShell";

export const metadata: Metadata = { title: "Hub | ArenaPulse" };

export default function HubPage() {
  return (
    <AuthGuard>
      <PlayerShell>
        <HubView />
      </PlayerShell>
    </AuthGuard>
  );
}
