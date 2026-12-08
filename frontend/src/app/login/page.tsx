"use client";

import AuthForm, { type AuthFieldConfig } from "@/components/AuthForm";
import { useAuth } from "@/context/AuthContext";
import { validateEmail, type FieldErrors } from "@/lib/auth";

const FIELDS: ReadonlyArray<AuthFieldConfig> = [
  { name: "email", label: "Email", type: "email", autoComplete: "email" },
  { name: "password", label: "Password", type: "password", autoComplete: "current-password" },
];

export default function LoginPage() {
  const { login } = useAuth();

  return (
    <AuthForm
      title="Sign in"
      submitLabel="Sign in"
      pendingLabel="Signing in…"
      fields={FIELDS}
      validate={({ email, password }) => {
        const errors: FieldErrors = {};
        const emailError = validateEmail(email);
        if (emailError) errors.email = emailError;
        if (!password) errors.password = "Enter your password.";
        return errors;
      }}
      onSubmit={({ email, password }) => login({ email: email.trim(), password })}
      footer={{ prompt: "New to the arena?", href: "/register", linkLabel: "Create an account" }}
    />
  );
}
