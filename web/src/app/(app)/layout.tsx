import Link from "next/link";
import { Suspense } from "react";
import { BotaoBusca, BuscaGlobal } from "@/components/busca-global";
import { NavegacaoInferior, NavegacaoLateral } from "@/components/casca/navegacao";
import { exigirUsuario } from "@/lib/sessao";

/**
 * Casca das áreas logadas (docs/03 §1): barra lateral no desktop, header + barra inferior
 * no mobile. Tudo aqui é estático, exceto o bloco da conta, que lê a sessão atrás de um
 * <Suspense> e também confirma, no servidor, que a sessão é válida.
 */
export default function LayoutApp({ children }: LayoutProps<"/">) {
  return (
    <BuscaGlobal>
      <a
        href="#conteudo"
        className="sr-only z-50 rounded-md bg-accent px-3 py-2 text-on-accent focus:not-sr-only focus:fixed focus:top-3 focus:left-3"
      >
        Pular para o conteúdo
      </a>

      <aside className="fixed inset-y-0 left-0 hidden w-60 flex-col gap-6 border-r border-border bg-surface px-4 py-6 lg:flex">
        <Link href="/" className="wordmark px-3 text-2xl text-accent-text" aria-label="Clio, biblioteca">
          Clio
        </Link>
        <BotaoBusca />
        <NavegacaoLateral />
        <div className="mt-auto">
          <Suspense fallback={<div className="h-14 animate-pulse rounded-md bg-surface-raised" aria-hidden />}>
            <ContaNaLateral />
          </Suspense>
        </div>
      </aside>

      <div className="flex flex-1 flex-col lg:pl-60">
        <header className="sticky top-0 z-30 flex h-14 items-center justify-between border-b border-border bg-bg/90 px-4 backdrop-blur lg:hidden">
          <Link href="/" className="wordmark text-xl text-accent-text" aria-label="Clio, biblioteca">
            Clio
          </Link>
          <BotaoBusca compacto />
        </header>

        <main id="conteudo" tabIndex={-1} className="mx-auto flex w-full max-w-5xl flex-1 flex-col gap-8 px-4 pt-6 pb-28 outline-none sm:px-6 lg:pt-10 lg:pb-12">
          {children}
        </main>
      </div>

      <NavegacaoInferior />
    </BuscaGlobal>
  );
}

async function ContaNaLateral() {
  const usuario = await exigirUsuario();
  return (
    <Link
      href="/perfil"
      className="flex items-center gap-3 rounded-md px-3 py-2 transition-colors hover:bg-surface-raised"
    >
      <span
        aria-hidden
        className="flex size-9 shrink-0 items-center justify-center rounded-full border border-accent/50 font-display text-sm text-accent-text"
      >
        {usuario.nomeExibicao.slice(0, 1).toUpperCase()}
      </span>
      <span className="min-w-0">
        <span className="block truncate text-sm text-text">{usuario.nomeExibicao}</span>
        <span className="block truncate text-xs text-text-secondary">{usuario.email}</span>
      </span>
    </Link>
  );
}
