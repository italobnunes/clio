import type { Metadata } from "next";
import Link from "next/link";
import { Suspense, type ReactNode } from "react";
import { CabecalhoPagina } from "@/components/cabecalho-pagina";
import { LinhaObra } from "../_biblioteca/cartao";
import { listarBiblioteca } from "../_biblioteca/consulta";
import { CartaoLancamento } from "../_catalogo/cartao-lancamento";
import { listarLancamentos } from "../_catalogo/lancamentos";

export const metadata: Metadata = { title: "Museion" };

const LINK =
  "rounded text-sm text-accent-text underline-offset-4 outline-none hover:underline focus-visible:ring-2 focus-visible:ring-accent/60";

/**
 * Museion, o catálogo (docs/03 §2.3). Na fase 1, dois trilhos: "Continue de onde parou" (o que
 * está em curso) e "Lançamentos" (estreias recentes de filmes e séries no TMDB).
 */
export default function PaginaCatalogo() {
  return (
    <>
      <CabecalhoPagina titulo="Museion" subtitulo="Descobrir obras" />
      <Suspense fallback={<EsqueletoTrilho titulo="Continue de onde parou" linhas />}>
        <Continue />
      </Suspense>
      <Suspense fallback={<EsqueletoTrilho titulo="Lançamentos" />}>
        <Lancamentos />
      </Suspense>
    </>
  );
}

function Trilho({ id, titulo, verTudo, children, rodape }: { id: string; titulo: string; verTudo?: string; children: ReactNode; rodape?: ReactNode }) {
  return (
    <section aria-labelledby={id} className="flex flex-col gap-3">
      <div className="flex items-baseline justify-between gap-3">
        <h2 id={id} className="wordmark text-base text-text">
          {titulo}
        </h2>
        {verTudo && (
          <Link href={verTudo} className={LINK}>
            Ver tudo
          </Link>
        )}
      </div>
      {children}
      {rodape}
    </section>
  );
}

function Aviso({ children }: { children: ReactNode }) {
  return <p className="rounded-md border border-dashed border-border px-4 py-6 text-center text-sm text-text-secondary">{children}</p>;
}

async function Continue() {
  const pagina = await listarBiblioteca(
    { acervo: null, genero: null, ano: null, nota: null, consumo: null, favoritos: false, ordem: "recentes", pagina: 1 },
    "em_curso",
    12,
  );
  return (
    <Trilho id="continue" titulo="Continue de onde parou" verTudo={pagina?.temMais ? "/?status=em_curso" : undefined}>
      {pagina === null ? (
        <Aviso>Não foi possível carregar o que está em curso agora. Tente novamente em instantes.</Aviso>
      ) : pagina.itens.length === 0 ? (
        <Aviso>
          Nada em curso. Quando você começar a ler ou assistir algo, ele aparece aqui, pronto para retomar.{" "}
          <Link href="/registrar" className={LINK}>
            Registrar uma obra
          </Link>
        </Aviso>
      ) : (
        <ul className="-mx-1 flex snap-x gap-3 overflow-x-auto px-1 pb-2 [scrollbar-width:thin]">
          {pagina.itens.map((item) => (
            <LinhaObra key={item.registroId} item={item} className="w-72 shrink-0 snap-start rounded-md border border-border bg-surface p-3" />
          ))}
        </ul>
      )}
    </Trilho>
  );
}

async function Lancamentos() {
  const lancamentos = await listarLancamentos();
  // Sem fonte de lançamentos configurada (sem o TMDB), o trilho nem aparece.
  if (lancamentos?.situacao === "nao_configurada") return null;

  const itens = lancamentos?.itens ?? [];
  const primeiro = lancamentos?.acervos[0];
  return (
    <Trilho
      id="lancamentos"
      titulo="Lançamentos"
      verTudo={itens.length > 0 && primeiro ? `/catalogo/lancamentos?acervo=${primeiro}` : undefined}
      rodape={itens.length > 0 && <p className="text-xs text-text-tertiary">Estreias dos últimos 60 dias, das mais populares. Dados do TMDB.</p>}
    >
      {itens.length === 0 ? (
        <Aviso>
          {lancamentos === null || lancamentos.situacao === "indisponivel"
            ? "Os lançamentos estão fora do ar agora. Tente novamente em instantes."
            : "Nenhum lançamento por enquanto."}
        </Aviso>
      ) : (
        <ul className="-mx-1 flex snap-x gap-3 overflow-x-auto px-1 pb-2 [scrollbar-width:thin]">
          {itens.map((item) => (
            <CartaoLancamento key={item.obra.idExterno} item={item} className="w-32 shrink-0 snap-start sm:w-36" />
          ))}
        </ul>
      )}
    </Trilho>
  );
}

function EsqueletoTrilho({ titulo, linhas = false }: { titulo: string; linhas?: boolean }) {
  return (
    <section className="flex flex-col gap-3" aria-busy>
      <h2 className="wordmark text-base text-text">{titulo}</h2>
      <div className="flex gap-3 overflow-hidden">
        {Array.from({ length: linhas ? 3 : 6 }, (_, i) => (
          <div key={i} aria-hidden className={linhas ? "h-28 w-72 shrink-0 animate-pulse rounded-md bg-surface-raised" : "aspect-[2/3] w-32 shrink-0 animate-pulse rounded-md bg-surface-raised sm:w-36"} />
        ))}
      </div>
    </section>
  );
}
