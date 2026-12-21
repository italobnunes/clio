import Link from "next/link";
import { Icones } from "@/components/icones";
import { apiDaRequisicao } from "@/lib/api/client";
import { obterAcervos } from "@/lib/acervos";
import type { Acervo } from "@/lib/obras";
import { comMeta, fracaoMeta, hrefPergaminho, unidade, type TotalAcervo } from "@/lib/tempo";
import { cn } from "@/lib/utils";
import { EditorMetas } from "./editor-metas";

/**
 * Clepsidra mínima (docs/06 §1, entrega 1.11): o total do ano por acervo e, para os acervos com
 * meta, um recipiente que se enche de dourado. O principal é o de maior progresso relativo.
 * O recipiente é decorativo: os números estão sempre em texto ao lado.
 */
export async function Clepsidra() {
  const api = await apiDaRequisicao();
  const [resposta, acervos] = await Promise.all([
    api.GET("/v1/clepsidra").catch(() => null),
    obterAcervos().catch(() => null),
  ]);
  const clepsidra = resposta?.data;
  if (!clepsidra || !acervos) {
    return (
      <p className="rounded-lg border border-dashed border-border px-4 py-6 text-center text-sm text-text-secondary">
        Não foi possível carregar a Clepsidra agora.
      </p>
    );
  }

  const ano = Number(clepsidra.ano);
  const recipientes = comMeta(clepsidra);
  const nome = (tipo: string) => acervos.find((a) => a.tipo === tipo);

  return (
    <section aria-labelledby="titulo-clepsidra" className="flex flex-col gap-5 rounded-lg border border-border bg-surface p-5 sm:p-6">
      <div className="flex items-baseline justify-between gap-3">
        <h2 id="titulo-clepsidra" className="wordmark flex items-center gap-2 text-base whitespace-nowrap text-text">
          <Icones.clepsidra aria-hidden className="size-4 text-accent-text" strokeWidth={1.5} />
          Clepsidra · {ano}
        </h2>
        <Link href={hrefPergaminho(null, ano)} className="rounded text-sm text-right text-accent-text underline-offset-4 outline-none hover:underline focus-visible:ring-2 focus-visible:ring-accent/60">
          Pergaminho do Tempo
        </Link>
      </div>

      {recipientes.length > 0 && (
        <ul className="flex flex-wrap items-end gap-6">
          {recipientes.map((total, i) => (
            <Recipiente key={total.acervo} total={total} acervo={nome(total.acervo)} principal={i === 0} />
          ))}
        </ul>
      )}

      <div className="flex flex-col gap-2">
        <h3 className="text-xs font-medium tracking-wide text-text-tertiary uppercase">Concluídos em {ano}</h3>
        <ul className="grid gap-2 sm:grid-cols-3">
          {clepsidra.acervos.map((total) => {
            const acervo = nome(total.acervo);
            const Icone = Icones[total.acervo];
            const concluidos = Number(total.concluidos);
            return (
              <li key={total.acervo} className="flex items-center gap-3 rounded-md border border-border px-3 py-2">
                <Icone aria-hidden className="size-5 shrink-0 text-text-tertiary" strokeWidth={1.5} />
                <span className="flex min-w-0 flex-col">
                  <span className="truncate text-xs text-text-secondary">{acervo?.nomeTematico ?? total.acervo}</span>
                  <span className="text-lg text-text tabular-nums">
                    {concluidos} <span className="text-sm text-text-secondary">{unidade(total.acervo, concluidos)}</span>
                  </span>
                </span>
              </li>
            );
          })}
        </ul>
      </div>

      <EditorMetas
        ano={Number(clepsidra.anoAtual)}
        acervos={clepsidra.acervos.map((t) => ({
          tipo: t.acervo,
          nome: nome(t.acervo)?.nomeTematico ?? t.acervo,
          meta: t.meta === null || t.meta === undefined ? null : Number(t.meta),
        }))}
        editavel={ano === Number(clepsidra.anoAtual)}
      />
    </section>
  );
}

function Recipiente({ total, acervo, principal }: { total: TotalAcervo; acervo: Acervo | undefined; principal: boolean }) {
  const fracao = fracaoMeta(total) ?? 0;
  const concluidos = Number(total.concluidos);
  const meta = Number(total.meta);
  const batida = fracao >= 1;
  return (
    <li className="flex items-end gap-3">
      {/* Recipiente de vidro com a água dourada subindo pela meta. Decorativo. */}
      <div
        aria-hidden
        className={cn(
          "relative overflow-hidden rounded-t-md rounded-b-[40%] border-2 border-accent/60 bg-surface-raised",
          principal ? "h-36 w-16" : "h-24 w-11",
        )}
      >
        <div className="absolute inset-x-0 bottom-0 bg-accent/80 transition-[height] duration-700" style={{ height: `${Math.min(fracao, 1) * 100}%` }} />
        <div className="absolute inset-x-1 top-1/3 h-px bg-accent/30" />
        <div className="absolute inset-x-1 top-2/3 h-px bg-accent/30" />
      </div>
      <div className="flex flex-col pb-1">
        <span className="text-xs text-text-secondary">{acervo?.nomeTematico ?? total.acervo}</span>
        <span className={cn("text-text tabular-nums", principal ? "text-2xl" : "text-lg")}>
          {concluidos} <span className="text-sm text-text-secondary">de {meta} {unidade(total.acervo, meta)}</span>
        </span>
        <span className={cn("text-xs", batida ? "text-accent-text" : "text-text-tertiary")}>
          {batida ? "Meta cumprida" : `${Math.round(fracao * 100)}% da meta`}
        </span>
      </div>
    </li>
  );
}
