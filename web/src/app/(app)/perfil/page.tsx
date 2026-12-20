import type { Metadata } from "next";
import Link from "next/link";
import { Suspense } from "react";
import { CabecalhoPagina } from "@/components/cabecalho-pagina";
import { Icones } from "@/components/icones";
import { Button } from "@/components/ui/button";
import { exigirUsuario } from "@/lib/sessao";
import { sair } from "../../(conta)/acoes";

export const metadata: Metadata = { title: "Perfil" };

/** Perfil (docs/03 §2.8). Clepsidra e Coroas chegam com as entregas 1.11 e a fase 4. */
export default function PaginaPerfil() {
  return (
    <>
      <CabecalhoPagina titulo="Perfil" subtitulo="Você" />
      <Suspense fallback={<div className="h-28 animate-pulse rounded-lg bg-surface" aria-hidden />}>
        <CartaoConta />
      </Suspense>
      <nav aria-label="Conta" className="flex flex-col gap-2 sm:flex-row">
        <Button asChild variant="outline">
          <Link href="/configuracoes">
            <Icones.configuracoes aria-hidden />
            Configurações
          </Link>
        </Button>
        <form action={sair}>
          <Button type="submit" variant="ghost" className="w-full sm:w-auto">
            <Icones.sair aria-hidden />
            Sair
          </Button>
        </form>
      </nav>
    </>
  );
}

async function CartaoConta() {
  const usuario = await exigirUsuario();
  return (
    <section aria-label="Sua conta" className="flex items-center gap-4 rounded-lg border border-border bg-surface p-5">
      <span
        aria-hidden
        className="flex size-14 shrink-0 items-center justify-center rounded-full border border-accent/50 font-display text-xl text-accent-text"
      >
        {usuario.nomeExibicao.slice(0, 1).toUpperCase()}
      </span>
      <div className="min-w-0">
        <p className="truncate font-literaria text-2xl text-text">{usuario.nomeExibicao}</p>
        <p className="truncate text-sm text-text-secondary">{usuario.email}</p>
      </div>
    </section>
  );
}
