"use client";

import { RotateCw } from "lucide-react";
import { useCallback, useEffect, useState } from "react";

/** Loads on mount and on retry. `load` must be referentially stable. */
export function useApiResource<T>(load: (signal: AbortSignal) => Promise<T>) {
  const [data, setData] = useState<T | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [attempt, setAttempt] = useState(0);
  const [settledAttempt, setSettledAttempt] = useState(-1);

  useEffect(() => {
    const controller = new AbortController();
    load(controller.signal).then(
      (value) => {
        if (controller.signal.aborted) return;
        setData(value);
        setSettledAttempt(attempt);
      },
      (cause: unknown) => {
        if (controller.signal.aborted) return;
        setError(cause instanceof Error ? cause.message : "Something went wrong.");
        setSettledAttempt(attempt);
      },
    );
    return () => controller.abort();
  }, [load, attempt]);

  const retry = useCallback(() => {
    setError(null);
    setAttempt((value) => value + 1);
  }, []);

  return { data, setData, error, isLoading: settledAttempt !== attempt, retry };
}

/** Placeholder shown until the first load succeeds. */
export function ResourceStatus({
  error,
  onRetry,
  label,
}: Readonly<{ error: string | null; onRetry: () => void; label: string }>) {
  if (!error) {
    return (
      <p role="status" className="mt-8 font-display text-lg text-haze">
        {label}
      </p>
    );
  }

  return (
    <div className="mt-8 rounded-sm border border-hazard bg-deck p-5">
      <p role="alert" className="text-hazard">
        {error}
      </p>
      <button type="button" onClick={onRetry} className="btn btn-secondary mt-4 h-10 gap-2 px-4">
        <RotateCw className="size-4" />
        Try again
      </button>
    </div>
  );
}
