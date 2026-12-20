import Link from "next/link";

/** Moldura das telas de conta: cartão central, sem navegação do app. */
export default function LayoutConta({ children }: { children: React.ReactNode }) {
  return (
    <main className="flex flex-1 flex-col items-center px-4 py-12 sm:py-20">
      <Link href="/" className="wordmark mb-10 text-3xl text-accent-text" aria-label="Clio, página inicial">
        Clio
      </Link>
      <div className="w-full max-w-sm rounded-lg border border-border bg-surface p-6 sm:p-8">{children}</div>
    </main>
  );
}
