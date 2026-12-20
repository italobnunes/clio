import { Suspense } from "react";
import Link from "next/link";
import { api } from "@/lib/api/client";
import { usuarioAtual } from "@/lib/sessao";
import { sair } from "./(conta)/acoes";

/**
 * Página provisória do esqueleto: prova a ligação web → API → banco
 * e a identidade visual (tokens, fontes, modo escuro).
 */
export default function Home() {
  return (
    <main className="mx-auto flex w-full max-w-3xl flex-1 flex-col gap-12 px-6 py-16">
      <nav aria-label="Conta" className="-mb-6 flex min-h-10 items-center justify-end gap-4 text-sm">
        <Suspense fallback={null}>
          <AreaDaConta />
        </Suspense>
      </nav>

      <header className="flex flex-col gap-3">
        <h1 className="wordmark text-5xl text-accent-text">Clio</h1>
        <p className="font-literaria text-2xl italic text-text-secondary">
          O registro do que você leu e assistiu.
        </p>
      </header>

      <section aria-labelledby="titulo-acervos" className="flex flex-col gap-4">
        <div>
          <h2 id="titulo-acervos" className="wordmark text-lg text-text">
            Biblioteca de Alexandria
          </h2>
          <p className="text-sm text-text-secondary">Seu acervo</p>
        </div>

        <Suspense fallback={<AcervosEsqueleto />}>
          <AcervosDaApi />
        </Suspense>
      </section>
    </main>
  );
}

async function AreaDaConta() {
  const usuario = await usuarioAtual();

  if (!usuario) {
    return (
      <>
        <Link href="/entrar" className="text-text-secondary hover:text-text">
          Entrar
        </Link>
        <Link
          href="/cadastro"
          className="rounded-md bg-accent px-3 py-1.5 font-medium text-on-accent transition-colors hover:bg-accent-hover"
        >
          Criar conta
        </Link>
      </>
    );
  }

  return (
    <>
      <span className="text-text-secondary">
        Olá, <span className="text-text">{usuario.nomeExibicao}</span>
      </span>
      <form action={sair}>
        <button type="submit" className="rounded-md border border-border px-3 py-1.5 text-text transition-colors hover:bg-surface-raised">
          Sair
        </button>
      </form>
    </>
  );
}

async function AcervosDaApi() {
  const { data, error } = await api.GET("/v1/status").catch(() => ({ data: undefined, error: true }));

  if (error || !data) {
    return (
      <p role="status" className="rounded-md border border-border bg-surface p-4 text-text-secondary">
        Não foi possível falar com a API agora. Verifique se ela está rodando e tente novamente.
      </p>
    );
  }

  return (
    <ul className="grid gap-3 sm:grid-cols-3">
      {data.acervos.map((acervo) => (
        <li
          key={acervo.tipo}
          className="rounded-md border border-border bg-surface p-4 transition-colors hover:bg-surface-raised"
        >
          <p className="font-literaria text-xl text-text">{acervo.nomeTematico}</p>
          <p className="text-sm text-text-secondary">{acervo.nomeFuncional}</p>
        </li>
      ))}
    </ul>
  );
}

function AcervosEsqueleto() {
  return (
    <ul className="grid gap-3 sm:grid-cols-3" aria-hidden>
      {[0, 1, 2].map((i) => (
        <li key={i} className="h-[76px] animate-pulse rounded-md border border-border bg-surface" />
      ))}
    </ul>
  );
}
