import type { Metadata } from "next";
import Link from "next/link";
import { Suspense } from "react";
import { Avatar } from "@/components/avatar";
import { CabecalhoPagina } from "@/components/cabecalho-pagina";
import { Icones } from "@/components/icones";
import { Button } from "@/components/ui/button";
import { exigirUsuario } from "@/lib/sessao";
import { sair } from "../../(conta)/acoes";
import { EditorAvatar } from "./editor-avatar";
import { Clepsidra } from "./clepsidra";

export const metadata: Metadata = { title: "Perfil" };

/** Perfil (docs/03 §2.8): conta e Clepsidra mínima. As Coroas chegam na fase 4. */
export default function PaginaPerfil() {
  return (
    <>
      <CabecalhoPagina titulo="Perfil" subtitulo="Você" />
      <Suspense fallback={<div className="h-28 animate-pulse rounded-lg bg-surface" aria-hidden />}>
        <CartaoConta />
      </Suspense>
      <Suspense fallback={<div className="h-56 animate-pulse rounded-lg bg-surface" aria-hidden />}>
        <Clepsidra />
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
    <section aria-label="Sua conta" className="flex flex-col gap-4 rounded-lg border border-border bg-surface p-5 sm:flex-row sm:items-center">
      <Avatar nome={usuario.nomeExibicao} imagem={usuario.avatar} sizes="4rem" className="size-16 text-2xl" />
      <div className="flex min-w-0 flex-1 flex-col gap-3">
        <div className="min-w-0">
          <p className="truncate font-literaria text-2xl text-text">{usuario.nomeExibicao}</p>
          <p className="truncate text-sm text-text-secondary">{usuario.email}</p>
          <Link href="/configuracoes#perfil" className="text-xs text-accent-text underline-offset-4 hover:underline">
            Editar nome e fuso horário
          </Link>
        </div>
        <EditorAvatar temAvatar={usuario.avatar !== null} />
      </div>
    </section>
  );
}
