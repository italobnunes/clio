import Link from "next/link";
import { Capa } from "@/components/capa";
import { Estrelas } from "@/components/estrelas";
import { nomeCiclo, numero, verbosDo } from "@/lib/biblioteca";
import { agruparPorMes, rotuloDia, type EntradaPergaminho } from "@/lib/tempo";

/**
 * Um ano do Pergaminho do Tempo (docs/03 §2.2): o ano e os meses como cabeçalhos de capítulo,
 * e cada ciclo concluído com capa, título, data, estrelas e o selo de releitura.
 * Sem estado: serve à página (servidor) e ao "carregar ano anterior" (cliente).
 */
export function AnoPergaminho({ ano, entradas }: { ano: number; entradas: EntradaPergaminho[] }) {
  const idTitulo = `pergaminho-${ano}`;
  return (
    <section aria-labelledby={idTitulo} className="flex flex-col gap-4">
      <h2 id={idTitulo} tabIndex={-1} className="wordmark text-center outline-none focus-visible:ring-2 focus-visible:ring-accent/60 rounded text-2xl tracking-[0.2em] text-accent-text">
        {ano}
        <span className="sr-only">
          {": "}
          {entradas.length} {entradas.length === 1 ? "conclusão" : "conclusões"}
        </span>
      </h2>
      {entradas.length === 0 ? (
        <p className="text-center text-sm text-text-secondary">Nada concluído neste ano.</p>
      ) : (
        agruparPorMes(ano, entradas).map((grupo) => (
          <section key={grupo.chave} aria-label={`${grupo.titulo}${grupo.chave.includes("-") ? ` de ${ano}` : ""}`} className="flex flex-col gap-2">
            <h3 className="wordmark flex items-center gap-3 text-xs tracking-[0.18em] text-text-secondary uppercase">
              <span aria-hidden className="h-px flex-1 bg-accent/40" />
              {grupo.titulo}
              <span aria-hidden className="h-px flex-1 bg-accent/40" />
            </h3>
            <ol className="flex flex-col">
              {grupo.entradas.map((entrada) => (
                <Entrada key={entrada.cicloId} entrada={entrada} />
              ))}
            </ol>
          </section>
        ))
      )}
    </section>
  );
}

function Entrada({ entrada }: { entrada: EntradaPergaminho }) {
  const { obra } = entrada;
  const nota = numero(entrada.nota);
  const dia = rotuloDia(entrada);
  const ciclo = Number(entrada.ciclo);
  return (
    <li>
      <Link
        href={`/obras/${obra.id}`}
        className="flex items-center gap-3 rounded-md px-2 py-2 outline-none hover:bg-surface-raised/60 focus-visible:ring-2 focus-visible:ring-accent/60"
      >
        <span className="w-12 shrink-0 text-right text-xs text-text-tertiary tabular-nums">{dia}</span>
        <Capa imagem={obra.capa ?? null} tipo={obra.tipo} sizes="2.5rem" className="w-10 rounded-sm" />
        <span className="flex min-w-0 flex-1 flex-col gap-0.5">
          <span className="truncate font-literaria text-lg leading-tight text-text">{obra.titulo}</span>
          <span className="flex flex-wrap items-center gap-x-2 gap-y-1">
            {nota !== null && <Estrelas nota={nota} tamanho="size-3.5" />}
            {entrada.releitura && (
              <span className="rounded-full border border-accent/50 px-2 text-[0.6875rem] text-accent-text">
                {obra.tipo === "livro" ? "releitura" : "reassistida"}
                <span className="sr-only"> ({nomeCiclo(ciclo, verbosDo(obra.tipo))})</span>
              </span>
            )}
            {entrada.emDia && (
              <span className="rounded-full border border-border px-2 text-[0.6875rem] text-text-secondary">em dia</span>
            )}
          </span>
        </span>
      </Link>
    </li>
  );
}
