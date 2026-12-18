"use client";

import { Play } from "lucide-react";
import Link from "next/link";
import { useEffect, useState } from "react";
import ArenaScope from "@/components/ArenaScope";
import { useAuth } from "@/context/AuthContext";
import { API_URL } from "@/lib/auth";

interface HealthResponse {
  status: string;
  database: string;
  timestamp: string;
}

export default function HomePage() {
  const { user, isLoading } = useAuth();
  const [health, setHealth] = useState<HealthResponse | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    fetch(`${API_URL}/api/health`)
      .then(async (res) => {
        if (!res.ok) {
          throw new Error(`HTTP ${res.status}`);
        }
        return (await res.json()) as HealthResponse;
      })
      .then((data) => setHealth(data))
      .catch((err: unknown) => {
        setError(err instanceof Error ? err.message : "Failed to reach API");
      });
  }, []);

  return (
    <main id="main-content" tabIndex={-1} className="mx-auto outline-none grid min-h-screen max-w-6xl content-center items-center gap-12 px-6 py-12 lg:grid-cols-2">
      <div>
        <h1 className="font-display text-5xl font-bold tracking-tight sm:text-7xl">ArenaPulse</h1>
        <p className="mt-4 max-w-md text-xl text-haze">
          2D top-down arena survival with persistent meta-progression.
        </p>

        <div className="mt-8 flex min-h-12 flex-wrap gap-4">
          {!isLoading && user && (
            <Link href="/hub" className="btn btn-primary">
              Enter the hub
            </Link>
          )}
          {!isLoading && !user && (
            <>
              <Link href="/register" className="btn btn-primary">
                Create account
              </Link>
              <Link href="/play?mode=guest" className="btn btn-secondary gap-2">
                <Play aria-hidden="true" className="size-5" />
                Play as Guest
              </Link>
              <Link href="/login" className="btn btn-secondary">
                Sign in
              </Link>
            </>
          )}
        </div>

        <p className="mt-4">
          <Link href="/leaderboard" className="font-semibold text-arc underline">
            View the leaderboard
          </Link>
        </p>

        <div role="status" className="mt-12 border-t border-rail pt-4 text-sm">
          {health && (
            <p className="text-arc">
              API: <span className="font-semibold">{health.status}</span> · Database:{" "}
              <span className="font-semibold">{health.database}</span>
            </p>
          )}
          {error && (
            <p className="text-hazard">
              Backend unreachable ({error})
            </p>
          )}
          {!health && !error && (
            <p className="text-haze">Checking backend &amp; database status...</p>
          )}
        </div>
      </div>

      <ArenaScope className="mx-auto w-full max-w-lg" />
    </main>
  );
}