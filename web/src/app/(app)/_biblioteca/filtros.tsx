"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useId, useTransition } from "react";
import { Icones } from "@/components/icones";
import { cn } from "@/lib/utils";
import { hrefBiblioteca, type FiltrosBiblioteca, type Ordem } from "@/lib/biblioteca";
import type { Genero } from "@/lib/obras";

const CLASSE_SELECT =
  "h-9 rounded-md border border-border bg-surface px-2 text-sm text-text outline-none focus-visible:ring-2 focus-visible:ring-accent/60";

/**
 * Filtros numa linha (docs/03 §2.1): gênero, período e ordem, mais a troca entre grade e
 * lista. Tudo vai para a URL. Nota e onde consumiu entram com o ritual de encerramento (1.8).
 */
export function Filtros({ filtros, generos, anos }: { filtros: FiltrosBiblioteca; generos: Genero[]; anos: number[] }) {
  const router = useRouter();
  const id = useId();
  const [pendente, iniciar] = useTransition();
  const ir = (mudancas: Partial<FiltrosBiblioteca>) =>
    iniciar(() => router.push(hrefBiblioteca(filtros, mudancas), { scroll: false }));
  const algumFiltro = filtros.genero !== null || filtros.ano !== null;

  return (
    <div className="flex flex-wrap items-end gap-3" aria-busy={pendente || undefined}>
      {generos.length > 0 && (
        <div className="flex flex-col gap-1">
          <label htmlFor={`${id}-genero`} className="text-xs text-text-secondary">Gênero</label>
          <select
            id={`${id}-genero`}
            value={filtros.genero ?? ""}
            onChange={(e) => ir({ genero: e.target.value || null })}
            className={CLASSE_SELECT}
          >
            <option value="">Todos</option>
            {generos.map((g) => (
              <option key={g.slug} value={g.slug}>{g.nome}</option>
            ))}
          </select>
        </div>
      )}
      {anos.length > 0 && (
        <div className="flex flex-col gap-1">
          <label htmlFor={`${id}-ano`} className="text-xs text-text-secondary">Período</label>
          <select
            id={`${id}-ano`}
            value={filtros.ano ?? ""}
            onChange={(e) => ir({ ano: e.target.value ? Number(e.target.value) : null })}
            className={CLASSE_SELECT}
          >
            <option value="">Qualquer ano</option>
            {anos.map((a) => (
              <option key={a} value={a}>{a < 0 ? `${-a} a.C.` : a}</option>
            ))}
          </select>
        </div>
      )}
      <div className="flex flex-col gap-1">
        <label htmlFor={`${id}-ordem`} className="text-xs text-text-secondary">Ordem</label>
        <select
          id={`${id}-ordem`}
          value={filtros.ordem}
          onChange={(e) => ir({ ordem: e.target.value as Ordem })}
          className={CLASSE_SELECT}
        >
          <option value="recentes">Mais recentes</option>
          <option value="titulo">Título (A–Z)</option>
        </select>
      </div>
      {algumFiltro && (
        <button
          type="button"
          onClick={() => ir({ genero: null, ano: null })}
          className="h-9 rounded-md px-2 text-sm text-accent-text underline-offset-4 outline-none hover:underline focus-visible:ring-2 focus-visible:ring-accent/60"
        >
          Limpar filtros
        </button>
      )}

      <div role="group" aria-label="Exibição" className="ml-auto flex rounded-md border border-border p-0.5">
        {(["grade", "lista"] as const).map((v) => {
          const Icone = v === "grade" ? Icones.grade : Icones.lista;
          const ativa = filtros.vista === v;
          return (
            <Link
              key={v}
              href={hrefBiblioteca(filtros, { vista: v, pagina: filtros.pagina })}
              scroll={false}
              aria-current={ativa ? "true" : undefined}
              aria-label={v === "grade" ? "Grade de capas" : "Lista compacta"}
              className={cn(
                "flex size-8 items-center justify-center rounded text-text-secondary outline-none hover:text-text focus-visible:ring-2 focus-visible:ring-accent/60",
                ativa && "bg-surface-raised text-accent-text",
              )}
            >
              <Icone aria-hidden className="size-4" />
            </Link>
          );
        })}
      </div>
    </div>
  );
}
