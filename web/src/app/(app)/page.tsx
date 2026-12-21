import type { Metadata } from "next";
import Link from "next/link";
import { redirect } from "next/navigation";
import { Suspense } from "react";
import { CabecalhoPagina } from "@/components/cabecalho-pagina";
import { EstadoVazio } from "@/components/estado-vazio";
import { Icones } from "@/components/icones";
import { Button } from "@/components/ui/button";
import { obterAcervos } from "@/lib/acervos";
import { usuarioAtual } from "@/lib/sessao";
import {
  ABAS,
  ROTULO_ABA,
  hrefBiblioteca,
  lerFiltros,
  type FiltrosBiblioteca,
  type PaginaBiblioteca,
  type StatusRegistro,
} from "@/lib/biblioteca";
import type { Acervo } from "@/lib/obras";
import { cn } from "@/lib/utils";
import { CartaoObra, LinhaObra } from "./_biblioteca/cartao";
import { contagemDe, listarBiblioteca } from "./_biblioteca/consulta";
import { Filtros } from "./_biblioteca/filtros";

export const metadata: Metadata = { title: "Biblioteca de Alexandria" };

/**
 * Biblioteca de Alexandria (docs/03 §2.1), a tela inicial: seletor de acervo, "Continue de
 * onde parou", abas de status, filtros e grade de capas ou lista compacta. Todo o estado
 * fica na URL.
 */
export default function PaginaBiblioteca({ searchParams }: PageProps<"/">) {
  return (
    <>
      <CabecalhoPagina titulo="Biblioteca de Alexandria" subtitulo="Seu acervo" />
      <Suspense fallback={<Esqueleto />}>
        <Conteudo searchParams={searchParams} />
      </Suspense>
    </>
  );
}

async function Conteudo({ searchParams }: Pick<PageProps<"/">, "searchParams">) {
  // searchParams antes de tudo: no build (prerender) a renderização para aqui, sem chamar a API.
  const busca = await searchParams;
  const acervos = await obterAcervos().catch(() => null);
  if (acervos === null) return <ForaDoAr />;
  const filtros = lerFiltros(busca, acervos.map((a) => a.tipo));

  let status: StatusRegistro = filtros.status ?? "em_curso";
  let pagina = await listarBiblioteca(filtros, status);
  if (pagina === null) return <ForaDoAr />;

  // Sem aba escolhida e nada em curso: abre a primeira aba que tem obras.
  if (filtros.status === null && contagemDe(pagina, "em_curso") === 0) {
    const primeira = ABAS.find((s) => contagemDe(pagina!, s) > 0);
    if (primeira) {
      status = primeira;
      pagina = await listarBiblioteca(filtros, status);
      if (pagina === null) return <ForaDoAr />;
    }
  }

  const total = ABAS.reduce((soma, s) => soma + contagemDe(pagina!, s), 0);
  const semFiltro = filtros.genero === null && filtros.ano === null && filtros.nota === null && filtros.consumo === null && !filtros.favoritos;
  if (total === 0 && semFiltro && filtros.acervo === null) {
    // Conta nova, de biblioteca vazia: vai para as boas-vindas (docs/03 §2.10), uma vez só.
    if ((await usuarioAtual())?.onboardingPendente) redirect("/boas-vindas");
    return <BibliotecaVazia />;
  }

  // A faixa "Continue de onde parou" aparece fora da aba Em curso, que já é ela.
  const emCurso = status === "em_curso" ? null : await listarBiblioteca({ ...filtros, genero: null, ano: null, nota: null, consumo: null, favoritos: false, ordem: "recentes", pagina: 1 }, "em_curso", 12);
  const atual = { ...filtros, status };

  return (
    <div className="flex flex-col gap-6">
      <SeletorAcervo acervos={acervos} filtros={atual} />
      {emCurso && emCurso.itens.length > 0 && <ContinueDeOndeParou pagina={emCurso} filtros={atual} />}
      <AbasStatus pagina={pagina} filtros={atual} />
      <Filtros filtros={atual} generos={pagina.generos} anos={pagina.anos.map(Number)} consumos={[...pagina.consumos]} />
      <Itens pagina={pagina} filtros={atual} acervos={acervos} status={status} />
    </div>
  );
}

const CLASSE_PILULA =
  "flex shrink-0 items-center gap-2 rounded-full border px-3 py-1.5 text-sm whitespace-nowrap outline-none focus-visible:ring-2 focus-visible:ring-accent/60";

/** Seletor de acervo: lista aberta, vinda da API (docs/04 §10). Novos acervos entram sem redesenho. */
function SeletorAcervo({ acervos, filtros }: { acervos: Acervo[]; filtros: FiltrosBiblioteca }) {
  const opcoes = [{ tipo: null, rotulo: "Todos", funcional: "todos os acervos" }, ...acervos.map((a) => ({ tipo: a.tipo, rotulo: a.nomeTematico, funcional: a.nomeFuncional.toLowerCase() }))];
  return (
    <nav aria-label="Acervo" className="-mx-1 overflow-x-auto px-1 py-0.5 [scrollbar-width:none]">
      <ul className="flex w-max gap-2">
        {opcoes.map((o) => {
          const ativo = filtros.acervo === o.tipo;
          const Icone = o.tipo ? Icones[o.tipo] : Icones.biblioteca;
          return (
            <li key={o.tipo ?? "todos"}>
              <Link
                href={hrefBiblioteca(filtros, { acervo: o.tipo, genero: null, ano: null })}
                aria-current={ativo ? "page" : undefined}
                title={o.funcional}
                className={cn(
                  CLASSE_PILULA,
                  ativo ? "border-accent bg-accent/10 text-accent-text" : "border-border text-text-secondary hover:text-text",
                )}
              >
                <Icone aria-hidden className="size-4" strokeWidth={1.5} />
                {o.rotulo}
                {o.tipo && <span className="sr-only"> ({o.funcional})</span>}
              </Link>
            </li>
          );
        })}
      </ul>
    </nav>
  );
}

function ContinueDeOndeParou({ pagina, filtros }: { pagina: PaginaBiblioteca; filtros: FiltrosBiblioteca }) {
  return (
    <section aria-labelledby="continue" className="flex flex-col gap-3">
      <div className="flex items-baseline justify-between gap-3">
        <h2 id="continue" className="wordmark text-base text-text">Continue de onde parou</h2>
        {pagina.temMais && (
          <Link href={hrefBiblioteca(filtros, { status: "em_curso" })} className="rounded text-sm text-accent-text underline-offset-4 outline-none hover:underline focus-visible:ring-2 focus-visible:ring-accent/60">
            Ver tudo
          </Link>
        )}
      </div>
      <ul className="-mx-1 flex snap-x gap-3 overflow-x-auto px-1 pb-2 [scrollbar-width:thin]">
        {pagina.itens.map((item) => (
          <LinhaObra key={item.registroId} item={item} className="w-72 shrink-0 snap-start rounded-md border border-border bg-surface p-3" />
        ))}
      </ul>
    </section>
  );
}

function AbasStatus({ pagina, filtros }: { pagina: PaginaBiblioteca; filtros: FiltrosBiblioteca }) {
  return (
    <nav aria-label="Status" className="-mx-1 overflow-x-auto border-b border-border px-1 [scrollbar-width:none]">
      <ul className="flex w-max gap-1">
        {ABAS.map((s) => {
          const ativa = filtros.status === s;
          return (
            <li key={s}>
              <Link
                href={hrefBiblioteca(filtros, { status: s })}
                aria-current={ativa ? "page" : undefined}
                className={cn(
                  "-mb-px flex items-center gap-2 border-b-2 px-3 py-2 text-sm whitespace-nowrap outline-none focus-visible:ring-2 focus-visible:ring-accent/60",
                  ativa ? "border-accent text-text" : "border-transparent text-text-secondary hover:text-text",
                )}
              >
                {ROTULO_ABA[s]}
                <span className={cn("rounded-full px-1.5 text-xs tabular-nums", ativa ? "bg-accent/15 text-accent-text" : "bg-surface-raised")}>
                  {contagemDe(pagina, s)}
                </span>
              </Link>
            </li>
          );
        })}
      </ul>
    </nav>
  );
}

function Itens({
  pagina,
  filtros,
  acervos,
  status,
}: {
  pagina: PaginaBiblioteca;
  filtros: FiltrosBiblioteca;
  acervos: Acervo[];
  status: StatusRegistro;
}) {
  if (pagina.itens.length === 0) {
    const acervo = acervos.find((a) => a.tipo === filtros.acervo);
    const filtrado = filtros.genero !== null || filtros.ano !== null;
    return (
      <p className="rounded-md border border-dashed border-border px-4 py-10 text-center text-sm text-text-secondary">
        {filtrado
          ? "Nada com esses filtros nesta aba."
          : `Nenhuma obra ${ROTULO_ABA[status].toLowerCase().replace(/s$/, "")}${acervo ? ` em ${acervo.nomeTematico}` : ""}.`}
      </p>
    );
  }

  const numero = Number(pagina.pagina);
  return (
    <div className="flex flex-col gap-6">
      <h2 className="sr-only">{ROTULO_ABA[status]}</h2>
      {filtros.vista === "lista" ? (
        <ul className="flex flex-col">
          {pagina.itens.map((item) => (
            <LinhaObra key={item.registroId} item={item} />
          ))}
        </ul>
      ) : (
        <ul className="grid grid-cols-3 gap-x-3 gap-y-6 sm:grid-cols-4 sm:gap-x-4 md:grid-cols-5 xl:grid-cols-6">
          {pagina.itens.map((item) => (
            <CartaoObra key={item.registroId} item={item} />
          ))}
        </ul>
      )}
      {(numero > 1 || pagina.temMais) && (
        <nav aria-label="Páginas" className="flex items-center justify-between gap-3">
          {numero > 1 ? (
            <Button asChild variant="outline">
              <Link href={hrefBiblioteca(filtros, { pagina: numero - 1 })}>Anteriores</Link>
            </Button>
          ) : <span />}
          <span className="text-sm text-text-secondary">Página {numero}</span>
          {pagina.temMais ? (
            <Button asChild variant="outline">
              <Link href={hrefBiblioteca(filtros, { pagina: numero + 1 })}>Próximas</Link>
            </Button>
          ) : <span />}
        </nav>
      )}
    </div>
  );
}

function BibliotecaVazia() {
  return (
    <EstadoVazio
      icone="biblioteca"
      titulo="Seu acervo ainda está vazio"
      acao={
        <Button asChild>
          <Link href="/registrar">Registrar uma obra</Link>
        </Button>
      }
    >
      Comece pelo livro, filme ou série que está lendo ou assistindo agora, ou por um que marcou você.
    </EstadoVazio>
  );
}

function ForaDoAr() {
  return (
    <EstadoVazio icone="erro" titulo="O acervo está fora do ar">
      Não foi possível carregar a sua biblioteca agora. Tente novamente em instantes.
    </EstadoVazio>
  );
}

function Esqueleto() {
  return (
    <div aria-hidden className="flex flex-col gap-6">
      <div className="h-9 w-80 max-w-full animate-pulse rounded-full bg-surface-raised" />
      <div className="h-10 animate-pulse rounded-md bg-surface-raised" />
      <div className="grid grid-cols-3 gap-3 sm:grid-cols-4 md:grid-cols-5 xl:grid-cols-6">
        {Array.from({ length: 6 }, (_, i) => (
          <div key={i} className="aspect-[2/3] animate-pulse rounded-md bg-surface-raised" />
        ))}
      </div>
    </div>
  );
}
