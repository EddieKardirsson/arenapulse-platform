import { ArrowLeft, Gamepad2 } from "lucide-react";
import type { Metadata } from "next";
import Link from "next/link";
import AuthGuard from "@/components/AuthGuard";
import PlayerShell from "@/components/PlayerShell";

export const metadata: Metadata = { title: "Arena | ArenaPulse" };

export default function PlayPage() {
  return (
    <AuthGuard>
      <PlayerShell>
        <h1 className="font-display text-3xl font-bold">Arena</h1>
        <div className="mt-8 flex flex-col items-center rounded-sm border border-dashed border-edge bg-deck px-6 py-16 text-center">
          <Gamepad2 className="size-12 text-arc" />
          <p className="mt-4 font-display text-xl font-bold">Arena WebGL client coming in Sprint 3</p>
          <p className="mt-2 max-w-prose text-haze">Your loadout is saved and will carry into your first run.</p>
          <Link href="/hub" className="btn btn-secondary mt-8 gap-2">
            <ArrowLeft className="size-5" />
            Back to hub
          </Link>
        </div>
      </PlayerShell>
    </AuthGuard>
  );
}
