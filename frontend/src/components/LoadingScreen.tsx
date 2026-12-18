export default function LoadingScreen({ label = "Loading…" }: Readonly<{ label?: string }>) {
  return (
    <main id="main-content" tabIndex={-1} className="outline-none flex min-h-screen items-center justify-center p-8">
      <p role="status" className="font-display text-lg text-haze">
        {label}
      </p>
    </main>
  );
}
