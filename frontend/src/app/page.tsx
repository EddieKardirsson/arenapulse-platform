"use client";

import { useEffect, useState } from "react";

interface HealthResponse {
  status: string;
  database: string;
  timestamp: string;
}

export default function HomePage() {
  const [health, setHealth] = useState<HealthResponse | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    const apiUrl = (process.env.NEXT_PUBLIC_API_URL ?? "http://localhost:5283").replace(/\/+$/, "");

    fetch(`${apiUrl}/api/health`)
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
    <main className="flex min-h-screen flex-col items-center justify-center p-8 text-center">
      <h1 className="text-4xl font-bold tracking-tight">ArenaPulse</h1>
      <p className="mt-3 max-w-md text-zinc-400">
        2D top-down arena survival with persistent meta-progression.
      </p>

      <div className="mt-8 rounded-lg border border-zinc-800 bg-zinc-900/60 px-6 py-4 text-sm">
        {health && (
          <p className="text-emerald-400">
            API: <span className="font-semibold">{health.status}</span> · Database:{" "}
            <span className="font-semibold">{health.database}</span>
          </p>
        )}
        {error && (
          <p className="text-rose-400">
            Backend unreachable ({error})
          </p>
        )}
        {!health && !error && (
          <p className="text-zinc-400">Checking backend &amp; database status...</p>
        )}
      </div>
    </main>
  );
}