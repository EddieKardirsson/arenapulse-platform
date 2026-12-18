/** First focusable element on every page. Hidden until it receives keyboard focus. */
export default function SkipLink() {
  return (
    <a
      href="#main-content"
      className="sr-only rounded-sm bg-pulse px-4 py-3 font-display font-semibold text-void focus:not-sr-only focus:fixed focus:top-3 focus:left-3 focus:z-50"
    >
      Skip to main content
    </a>
  );
}
