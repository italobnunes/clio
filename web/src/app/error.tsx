"use client";

import { Icones } from "@/components/icones";
import { Button } from "@/components/ui/button";

/** Erro inesperado numa rota (docs/02 §5): mesmo tom, com uma ação clara. */
export default function Erro({ reset }: { error: Error & { digest?: string }; reset: () => void }) {
  return (
    <main className="flex flex-1 flex-col items-center justify-center gap-4 px-6 py-20 text-center">
      <span className="flex size-16 items-center justify-center rounded-full border border-danger/50 text-danger">
        <Icones.erro aria-hidden className="size-7" strokeWidth={1.5} />
      </span>
      <h1 className="font-literaria text-3xl text-text">Algo saiu do lugar</h1>
      <p className="max-w-sm text-sm text-text-secondary">
        Não conseguimos carregar esta página. Seus registros estão a salvo; tente de novo em instantes.
      </p>
      <Button onClick={reset}>Tentar novamente</Button>
    </main>
  );
}
