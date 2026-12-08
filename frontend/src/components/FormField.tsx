import type { InputHTMLAttributes } from "react";

interface FormFieldProps extends Omit<InputHTMLAttributes<HTMLInputElement>, "id" | "name"> {
  /** Used as both `id` and `name`. */
  name: string;
  label: string;
  error?: string;
  hint?: string;
}

export default function FormField({ name, label, error, hint, ...input }: Readonly<FormFieldProps>) {
  const messageId = `${name}-message`;
  const message = error ?? hint;

  return (
    <div>
      <label htmlFor={name} className="block font-medium text-frost">
        {label}
      </label>
      <input
        {...input}
        id={name}
        name={name}
        aria-invalid={error ? true : undefined}
        aria-describedby={message ? messageId : undefined}
        className="mt-1.5 block h-12 w-full rounded-sm border border-edge bg-void px-3.5 text-base text-frost aria-invalid:border-hazard"
      />
      {message && (
        <p id={messageId} className={`mt-1.5 text-sm ${error ? "text-hazard" : "text-haze"}`}>
          {message}
        </p>
      )}
    </div>
  );
}
