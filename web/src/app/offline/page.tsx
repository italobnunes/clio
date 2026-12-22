import type { Metadata } from "next";
import { BotaoTentarDeNovo } from "./tentar";

export const metadata: Metadata = { title: "Sem conexão", robots: { index: false } };

/**
 * Página de reserva do service worker (docs/02, estados de erro e offline): aparece quando não
 * há rede e esta página ainda não foi guardada no aparelho. Estática, sem dados da conta.
 */
export default function PaginaOffline() {
  return (
    <main className="mx-auto flex w-full max-w-md flex-1 flex-col items-center justify-center gap-5 px-6 py-16 text-center">
      <p className="wordmark text-2xl text-accent-text">Clio</p>
      <h1 className="font-literaria text-3xl text-text">Sem conexão</h1>
      <p className="text-sm text-text-secondary">
        Esta página ainda não foi guardada neste aparelho. A biblioteca e as obras que você já abriu continuam disponíveis, e as
        atualizações de progresso feitas sem rede são enviadas quando a conexão voltar.
      </p>
      <div className="flex flex-wrap justify-center gap-3">
        <BotaoTentarDeNovo />
        {/* Navegação completa de propósito: sem rede, quem responde é o service worker, não o roteador. */}
        {/* eslint-disable-next-line @next/next/no-html-link-for-pages */}
        <a href="/" className="inline-flex h-9 items-center rounded-md border border-border px-4 text-sm text-text hover:bg-surface-raised">
          Abrir a biblioteca
        </a>
      </div>
    </main>
  );
}
