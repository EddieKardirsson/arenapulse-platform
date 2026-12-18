"use client";

import AuthForm, { type AuthFieldConfig } from "@/components/AuthForm";
import { useAuth } from "@/context/AuthContext";
import { validateEmail, validateNewPassword, validateUsername, type FieldErrors } from "@/lib/auth";

const FIELDS: ReadonlyArray<AuthFieldConfig> = [
  { name: "username", label: "Username", type: "text", autoComplete: "username", hint: "3–50 letters, digits, _ or -." },
  {
    name: "email",
    label: "Email",
    type: "email",
    autoComplete: "email",
    hint: "Use a fictional email (e.g. fake.person@example.com) — no verification email is sent. Remember it and your password to sign back in.",
  },
  { name: "password", label: "Password", type: "password", autoComplete: "new-password", hint: "At least 8 characters." },
  { name: "confirmPassword", label: "Confirm password", type: "password", autoComplete: "new-password" },
];

export default function RegisterPage() {
  const { register } = useAuth();

  return (
    <AuthForm
      title="Create your account"
      submitLabel="Create account"
      pendingLabel="Creating account…"
      fields={FIELDS}
      validate={({ username, email, password, confirmPassword }) => {
        const errors: FieldErrors = {};
        const usernameError = validateUsername(username);
        const emailError = validateEmail(email);
        const passwordError = validateNewPassword(password);
        if (usernameError) errors.username = usernameError;
        if (emailError) errors.email = emailError;
        if (passwordError) errors.password = passwordError;
        if (!confirmPassword) errors.confirmPassword = "Enter the password again.";
        else if (confirmPassword !== password) errors.confirmPassword = "Passwords don't match.";
        return errors;
      }}
      onSubmit={({ username, email, password }) =>
        register({ username: username.trim(), email: email.trim(), password })
      }
      footer={{ prompt: "Already have an account?", href: "/login", linkLabel: "Sign in" }}
    />
  );
}
