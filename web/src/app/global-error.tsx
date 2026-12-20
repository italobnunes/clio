"use client";

import "./globals.css";

/** Último recurso: erro no próprio layout raiz. Sem fontes nem casca, só o essencial. */
export default function ErroGlobal({ reset }: { error: Error & { digest?: string }; reset: () => void }) {
  return (
    <html lang="pt-BR">
      <body className="flex min-h-screen flex-col items-center justify-center gap-4 px-6 text-center">
        <h1 className="text-2xl text-text">O Clio teve um problema</h1>
        <p className="max-w-sm text-sm text-text-secondary">Tente recarregar. Seus registros estão a salvo.</p>
        <button
          type="button"
          onClick={reset}
          className="rounded-md bg-accent px-4 py-2.5 font-medium text-on-accent hover:bg-accent-hover"
        >
          Tentar novamente
        </button>
      </body>
    </html>
  );
}
