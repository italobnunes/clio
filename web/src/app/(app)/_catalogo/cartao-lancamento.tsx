"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useState, useTransition } from "react";
import { Capa } from "@/components/capa";
import { ROTULO_STATUS } from "@/lib/biblioteca";
import { ROTULO_TIPO, formatarAno, type Lancamento } from "@/lib/obras";
import { cn } from "@/lib/utils";
import { importarObra } from "./acoes";

/**
 * Capa de um lançamento. O que já está no Clio abre direto a página da obra; o resto é trazido
 * da fonte externa no clique (docs/04 §6) e então abre. O status aparece se já está na biblioteca.
 */
export function CartaoLancamento({ item, className }: { item: Lancamento; className?: string }) {
  const router = useRouter();
  const [abrindo, iniciar] = useTransition();
  const [erro, setErro] = useState<string | null>(null);
  const { obra } = item;
  const legenda = [ROTULO_TIPO[obra.tipo], formatarAno(obra.ano)].filter(Boolean).join(" · ");

  const conteudo = (
    <>
      <Capa imagem={obra.capa} tipo={obra.tipo} titulo={obra.titulo} sizes="9rem" className={cn("w-full transition-opacity", abrindo && "opacity-60")} />
      <span className="line-clamp-2 text-sm text-text">{obra.titulo}</span>
    </>
  );

  function abrir() {
    setErro(null);
    iniciar(async () => {
      const resultado = await importarObra(obra.fonte, obra.idExterno, crypto.randomUUID());
      if (resultado.ok) router.push(`/obras/${resultado.obraId}`);
      else setErro(resultado.mensagem);
    });
  }

  const alvo =
    "flex flex-col gap-2 rounded-md text-left outline-none focus-visible:ring-2 focus-visible:ring-accent/60 focus-visible:ring-offset-2 focus-visible:ring-offset-bg";

  return (
    <li className={cn("flex flex-col gap-1", className)}>
      {item.obraId ? (
        <Link href={`/obras/${item.obraId}`} className={alvo}>
          {conteudo}
        </Link>
      ) : (
        <button type="button" onClick={abrir} disabled={abrindo} aria-busy={abrindo} className={cn(alvo, "cursor-pointer disabled:cursor-wait")}>
          {conteudo}
        </button>
      )}
      <p className="flex flex-wrap items-center gap-1.5 text-xs text-text-tertiary">
        {item.biblioteca ? <span className="rounded-full bg-accent/15 px-2 py-0.5 text-accent-text">{ROTULO_STATUS[item.biblioteca.status]}</span> : null}
        <span>{abrindo ? "Abrindo…" : legenda}</span>
      </p>
      {erro && (
        <p role="alert" className="text-xs text-danger">
          {erro}
        </p>
      )}
    </li>
  );
}
