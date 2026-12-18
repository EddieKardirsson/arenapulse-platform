import { ArrowLeft } from "lucide-react";
import type { Metadata } from "next";
import Link from "next/link";
import AuthGuard from "@/components/AuthGuard";
import UnityGameWrapper from "@/components/game/UnityGameWrapper";
import PlayerShell from "@/components/PlayerShell";
import { toPlayMode } from "@/types/game-bridge";

export const metadata: Metadata = { title: "Arena | ArenaPulse" };

export default async function PlayPage({
  searchParams,
}: Readonly<{ searchParams: Promise<{ mode?: string | string[] }> }>) {
  const mode = toPlayMode((await searchParams).mode);

  const isGuest = mode === "guest";
  const game = (
    <PlayerShell wide>
      <div className="mx-auto mb-6 flex max-w-[1280px] items-center justify-between gap-4">
        <h1 className="font-display text-3xl font-bold">Arena</h1>
        <Link href={isGuest ? "/" : "/hub"} className="btn btn-secondary h-10 gap-2 px-4">
          <ArrowLeft aria-hidden="true" className="size-4" />
          {isGuest ? "Back to home" : "Back to hub"}
        </Link>
      </div>
      {/* A new mode gets a new Unity instance, so it never changes mid-session. */}
      <UnityGameWrapper key={mode} mode={mode} />
    </PlayerShell>
  );

  return isGuest ? game : <AuthGuard>{game}</AuthGuard>;
}
