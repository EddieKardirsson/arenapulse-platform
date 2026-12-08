export const API_URL = (process.env.NEXT_PUBLIC_API_URL ?? "http://localhost:5283").replace(/\/+$/, "");

/** Presence flag only, read by `proxy.ts`. The API validates the real token on every request. */
export const AUTH_COOKIE = "arenapulse_authed";
const STORAGE_KEY = "arenapulse_auth";

// Mirrors the backend DTOs in `Contracts/AuthContracts.cs`.
export interface RegisterRequest {
  email: string;
  username: string;
  password: string;
}

export interface LoginRequest {
  email: string;
  password: string;
}

export interface AuthResponse {
  token: string;
  expiresAtUtc: string;
  userId: string;
  email: string;
  username: string;
}

export type AuthField = "email" | "username" | "password" | "confirmPassword";
export type FieldErrors = Partial<Record<AuthField, string>>;

export class ApiError extends Error {
  constructor(
    message: string,
    readonly status: number,
    readonly fieldErrors: FieldErrors = {},
  ) {
    super(message);
    this.name = "ApiError";
  }
}

const listeners = new Set<() => void>();
let cachedRaw: string | null | undefined;
let cachedSession: AuthResponse | null = null;

function isAuthResponse(value: unknown): value is AuthResponse {
  if (typeof value !== "object" || value === null) return false;
  const record = value as Record<string, unknown>;
  return ["token", "expiresAtUtc", "userId", "email", "username"].every(
    (key) => typeof record[key] === "string",
  );
}

function parseSession(raw: string | null): AuthResponse | null {
  if (!raw) return null;
  try {
    const value: unknown = JSON.parse(raw);
    return isAuthResponse(value) ? value : null;
  } catch {
    return null;
  }
}

function syncCookie(session: AuthResponse | null): void {
  const expires = session ? new Date(session.expiresAtUtc) : new Date(0);
  const secure = window.location.protocol === "https:" ? "; Secure" : "";
  document.cookie = `${AUTH_COOKIE}=${session ? "1" : ""}; Path=/; SameSite=Lax; Expires=${expires.toUTCString()}${secure}`;
}

/** The stored, unexpired session. Re-reading a changed value also realigns the indicator cookie. */
export function getSession(): AuthResponse | null {
  const raw = window.localStorage.getItem(STORAGE_KEY);
  if (raw !== cachedRaw) {
    cachedRaw = raw;
    cachedSession = parseSession(raw);
    syncCookie(cachedSession);
  }
  return cachedSession && Date.parse(cachedSession.expiresAtUtc) > Date.now() ? cachedSession : null;
}

function notify(): void {
  listeners.forEach((listener) => listener());
}

export function saveSession(session: AuthResponse): void {
  window.localStorage.setItem(STORAGE_KEY, JSON.stringify(session));
  getSession();
  notify();
}

export function clearSession(): void {
  window.localStorage.removeItem(STORAGE_KEY);
  cachedRaw = null;
  cachedSession = null;
  syncCookie(null);
  notify();
}

/** Notifies on sign-in and sign-out, including those made in another tab. */
export function subscribeSession(listener: () => void): () => void {
  listeners.add(listener);
  window.addEventListener("storage", listener);
  return () => {
    listeners.delete(listener);
    window.removeEventListener("storage", listener);
  };
}

interface ProblemDetails {
  title?: string;
  errors?: Record<string, string[]>;
}

async function toApiError(response: Response): Promise<ApiError> {
  const problem = (await response.json().catch(() => null)) as ProblemDetails | null;
  const fieldErrors: FieldErrors = {};
  for (const [field, messages] of Object.entries(problem?.errors ?? {})) {
    fieldErrors[field as AuthField] = messages[0];
  }

  const message =
    response.status === 400
      ? "Check the highlighted fields and try again."
      : response.status < 500 && problem?.title
        ? problem.title
        : "The server couldn't complete that. Try again in a moment.";

  return new ApiError(message, response.status, fieldErrors);
}

async function postAuth(path: string, body: LoginRequest | RegisterRequest): Promise<AuthResponse> {
  let response: Response;
  try {
    response = await fetch(`${API_URL}${path}`, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify(body),
    });
  } catch {
    throw new ApiError("Can't reach the ArenaPulse server. Check your connection and try again.", 0);
  }

  if (!response.ok) throw await toApiError(response);
  return (await response.json()) as AuthResponse;
}

export const requestLogin = (body: LoginRequest) => postAuth("/api/auth/login", body);
export const requestRegister = (body: RegisterRequest) => postAuth("/api/auth/register", body);

/** `fetch` against the ArenaPulse API with the bearer token attached. A 401 ends the session. */
export async function authFetch(path: `/${string}`, init: RequestInit = {}): Promise<Response> {
  const session = getSession();
  const headers = new Headers(init.headers);
  if (session) headers.set("Authorization", `Bearer ${session.token}`);

  const response = await fetch(`${API_URL}${path}`, { ...init, headers });
  if (response.status === 401 && session && getSession()?.token === session.token) clearSession();
  return response;
}

// Client-side copies of the server rules in `Services/AuthService.cs`.
export function validateEmail(value: string): string | undefined {
  const email = value.trim();
  if (!email) return "Enter your email.";
  if (email.length > 255) return "Use at most 255 characters.";
  if (!/^[^@\s]+@[^@\s]+\.[^@\s]+$/.test(email)) return "Enter an email like name@example.com.";
}

export function validateUsername(value: string): string | undefined {
  const username = value.trim();
  if (!username) return "Enter a username.";
  if (!/^[A-Za-z0-9_-]{3,50}$/.test(username)) return "Use 3–50 letters, digits, _ or -.";
}

export function validateNewPassword(value: string): string | undefined {
  if (!value) return "Enter a password.";
  if (value.length < 8) return "Use at least 8 characters.";
  if (new TextEncoder().encode(value).length > 72) return "Use a shorter password (72 bytes at most).";
}
