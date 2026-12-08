"use client";

import { createContext, useCallback, useContext, useEffect, useMemo, useSyncExternalStore } from "react";
import {
  clearSession,
  getSession,
  requestLogin,
  requestRegister,
  saveSession,
  subscribeSession,
  type AuthResponse,
  type LoginRequest,
  type RegisterRequest,
} from "@/lib/auth";

export { authFetch } from "@/lib/auth";

export type AuthUser = Pick<AuthResponse, "userId" | "email" | "username">;

interface AuthContextValue {
  user: AuthUser | null;
  token: string | null;
  /** True until the stored session has been read in the browser. */
  isLoading: boolean;
  login: (request: LoginRequest) => Promise<void>;
  register: (request: RegisterRequest) => Promise<void>;
  logout: () => void;
}

const AuthContext = createContext<AuthContextValue | null>(null);

const getServerSession = () => undefined;

export function AuthProvider({ children }: Readonly<{ children: React.ReactNode }>) {
  const session = useSyncExternalStore<AuthResponse | null | undefined>(
    subscribeSession,
    getSession,
    getServerSession,
  );

  useEffect(() => {
    if (!session) return;
    // setTimeout overflows past 2^31-1 ms.
    const delay = Math.min(Date.parse(session.expiresAtUtc) - Date.now(), 2_147_483_647);
    const timer = window.setTimeout(clearSession, delay);
    return () => window.clearTimeout(timer);
  }, [session]);

  const login = useCallback(async (request: LoginRequest) => {
    saveSession(await requestLogin(request));
  }, []);

  const register = useCallback(async (request: RegisterRequest) => {
    saveSession(await requestRegister(request));
  }, []);

  const value = useMemo<AuthContextValue>(
    () => ({
      user: session ? { userId: session.userId, email: session.email, username: session.username } : null,
      token: session?.token ?? null,
      isLoading: session === undefined,
      login,
      register,
      logout: clearSession,
    }),
    [session, login, register],
  );

  return <AuthContext value={value}>{children}</AuthContext>;
}

export function useAuth(): AuthContextValue {
  const context = useContext(AuthContext);
  if (!context) throw new Error("useAuth must be used inside <AuthProvider>.");
  return context;
}
