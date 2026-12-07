import type { Metadata } from "next";
import AuthGuard from "@/components/AuthGuard";
import ArmoryView from "@/components/ArmoryView";
import PlayerShell from "@/components/PlayerShell";

export const metadata: Metadata = { title: "Armory | ArenaPulse" };

export default function ArmoryPage() {
  return (
    <AuthGuard>
      <PlayerShell>
        <ArmoryView />
      </PlayerShell>
    </AuthGuard>
  );
}
