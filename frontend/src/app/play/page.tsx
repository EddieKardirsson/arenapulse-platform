import { ArrowLeft } from "lucide-react";
import type { Metadata } from "next";
import Link from "next/link";
import AuthGuard from "@/components/AuthGuard";
import UnityGameWrapper from "@/components/game/UnityGameWrapper";
import PlayerShell from "@/components/PlayerShell";

export const metadata: Metadata = { title: "Arena | ArenaPulse" };

export default function PlayPage() {
  return (
    <AuthGuard>
      <PlayerShell wide>
        <div className="mx-auto mb-6 flex max-w-[1280px] items-center justify-between gap-4">
          <h1 className="font-display text-3xl font-bold">Arena</h1>
          <Link href="/hub" className="btn btn-secondary h-10 gap-2 px-4">
            <ArrowLeft aria-hidden="true" className="size-4" />
            Back to hub
          </Link>
        </div>
        <UnityGameWrapper />
      </PlayerShell>
    </AuthGuard>
  );
}
