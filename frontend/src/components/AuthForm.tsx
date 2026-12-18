"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useEffect, useState, type ComponentProps } from "react";
import ArenaScope from "@/components/ArenaScope";
import FormField from "@/components/FormField";
import LoadingScreen from "@/components/LoadingScreen";
import { useAuth } from "@/context/AuthContext";
import { ApiError, type AuthField, type FieldErrors } from "@/lib/auth";

export interface AuthFieldConfig {
  name: AuthField;
  label: string;
  type: "text" | "email" | "password";
  autoComplete: string;
  hint?: string;
}

export type AuthValues = Record<AuthField, string>;

interface AuthFormProps {
  title: string;
  submitLabel: string;
  pendingLabel: string;
  fields: ReadonlyArray<AuthFieldConfig>;
  validate: (values: AuthValues) => FieldErrors;
  onSubmit: (values: AuthValues) => Promise<void>;
  footer: { prompt: string; href: "/login" | "/register"; linkLabel: string };
}

type SubmitHandler = NonNullable<ComponentProps<"form">["onSubmit"]>;

const EMPTY_VALUES: AuthValues = { username: "", email: "", password: "", confirmPassword: "" };

export default function AuthForm({
  title,
  submitLabel,
  pendingLabel,
  fields,
  validate,
  onSubmit,
  footer,
}: Readonly<AuthFormProps>) {
  const { user, isLoading } = useAuth();
  const router = useRouter();
  const [values, setValues] = useState<AuthValues>(EMPTY_VALUES);
  const [errors, setErrors] = useState<FieldErrors>({});
  const [banner, setBanner] = useState<string | null>(null);
  const [isPending, setIsPending] = useState(false);

  // Covers both a fresh sign-in and arriving here already signed in.
  useEffect(() => {
    if (user) router.replace("/hub");
  }, [user, router]);

  if (isLoading || user) return <LoadingScreen label={user ? "Entering the hub…" : "Loading…"} />;

  const handleSubmit: SubmitHandler = async (event) => {
    event.preventDefault();
    const form = event.currentTarget;
    const focusFirst = (invalid: FieldErrors) => {
      const first = fields.find((field) => invalid[field.name]);
      if (first) form.querySelector<HTMLInputElement>(`#${first.name}`)?.focus();
    };

    const invalid = validate(values);
    setErrors(invalid);
    setBanner(null);
    if (Object.keys(invalid).length > 0) {
      focusFirst(invalid);
      return;
    }

    setIsPending(true);
    try {
      await onSubmit(values);
    } catch (error) {
      if (error instanceof ApiError) {
        setErrors(error.fieldErrors);
        setBanner(error.message);
        focusFirst(error.fieldErrors);
      } else {
        setBanner("Something went wrong in the browser. Reload the page and try again.");
      }
    } finally {
      setIsPending(false);
    }
  };

  return (
    <div className="grid min-h-screen lg:grid-cols-[1.1fr_1fr]">
      <div aria-hidden="true" className="hidden items-center justify-center border-r border-rail p-12 lg:flex">
        <ArenaScope className="w-full max-w-xl" />
      </div>

      <main id="main-content" tabIndex={-1} className="outline-none flex flex-col justify-center px-6 py-12 sm:px-12">
        <div className="mx-auto w-full max-w-sm">
          <Link href="/" className="font-display text-lg font-bold text-arc">
            ArenaPulse
          </Link>
          <h1 className="mt-6 font-display text-3xl font-bold">{title}</h1>

          {banner && (
            <p role="alert" className="mt-6 border-l-4 border-hazard bg-deck px-4 py-3 text-hazard">
              {banner}
            </p>
          )}

          <p className="mt-6 text-sm text-haze">All fields are required.</p>

          <form noValidate onSubmit={handleSubmit} className="mt-3 space-y-5">
            {fields.map((field) => (
              <FormField
                key={field.name}
                {...field}
                required
                value={values[field.name]}
                error={errors[field.name]}
                onChange={(event) => {
                  const { value } = event.target;
                  setValues((current) => ({ ...current, [field.name]: value }));
                  setErrors((current) => ({ ...current, [field.name]: undefined }));
                }}
              />
            ))}
            <button type="submit" disabled={isPending} className="btn btn-primary w-full">
              {isPending ? pendingLabel : submitLabel}
            </button>
          </form>

          <p className="mt-6 text-haze">
            {footer.prompt}{" "}
            <Link href={footer.href} className="text-arc underline underline-offset-4">
              {footer.linkLabel}
            </Link>
          </p>
        </div>
      </main>
    </div>
  );
}
