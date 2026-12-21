import type { Metadata } from "next";
import Link from "next/link";
import { Suspense } from "react";
import { CabecalhoPagina } from "@/components/cabecalho-pagina";
import { EstadoVazio } from "@/components/estado-vazio";
import { ROTULO_TIPO, type TipoObra } from "@/lib/obras";
import { cn } from "@/lib/utils";
import { CartaoLancamento } from "../../_catalogo/cartao-lancamento";
import { listarLancamentos } from "../../_catalogo/lancamentos";

export const metadata: Metadata = { title: "Lançamentos" };

const PLURAL: Record<TipoObra, string> = { livro: "Livros", filme: "Filmes", serie: "Séries" };

/** "Ver tudo" do trilho Lançamentos: um acervo por vez, em grade. O acervo fica na URL. */
export default function PaginaLancamentos({ searchParams }: PageProps<"/catalogo/lancamentos">) {
  return (
    <>
      <CabecalhoPagina titulo="Lançamentos" subtitulo="Estreias dos últimos 60 dias, das mais populares" />
      <Suspense fallback={<div aria-hidden className="h-96 animate-pulse rounded-md bg-surface-raised" />}>
        <Conteudo searchParams={searchParams} />
      </Suspense>
    </>
  );
}

async function Conteudo({ searchParams }: Pick<PageProps<"/catalogo/lancamentos">, "searchParams">) {
  const { acervo } = await searchParams;
  const pedido = acervo === "filme" || acervo === "serie" ? acervo : "filme";
  const lancamentos = await listarLancamentos(pedido);

  if (lancamentos === null || lancamentos.situacao !== "ok" || lancamentos.itens.length === 0) {
    const foraDoAr = lancamentos === null || lancamentos.situacao === "indisponivel";
    return (
      <EstadoVazio icone={foraDoAr ? "erro" : "catalogo"} titulo={foraDoAr ? "Os lançamentos estão fora do ar" : "Nenhum lançamento por enquanto"}>
        {foraDoAr ? "Não foi possível falar com o catálogo externo agora. Tente novamente em instantes." : "Volte daqui a alguns dias."}
      </EstadoVazio>
    );
  }

  return (
    <>
      {lancamentos.acervos.length > 1 && (
        <nav aria-label="Acervo" className="-mt-4 border-b border-border">
          <ul className="flex gap-1">
            {lancamentos.acervos.map((a) => (
              <li key={a}>
                <Link
                  href={`/catalogo/lancamentos?acervo=${a}`}
                  aria-current={a === pedido ? "page" : undefined}
                  className={cn(
                    "-mb-px flex border-b-2 px-3 py-2 text-sm outline-none focus-visible:ring-2 focus-visible:ring-accent/60",
                    a === pedido ? "border-accent text-text" : "border-transparent text-text-secondary hover:text-text",
                  )}
                >
                  {PLURAL[a]}
                </Link>
              </li>
            ))}
          </ul>
        </nav>
      )}
      <h2 className="sr-only">{PLURAL[pedido]}</h2>
      <ul className="grid grid-cols-[repeat(auto-fill,minmax(8rem,1fr))] gap-x-4 gap-y-6">
        {lancamentos.itens.map((item) => (
          <CartaoLancamento key={item.obra.idExterno} item={item} />
        ))}
      </ul>
      <p className="text-xs text-text-tertiary">
        {ROTULO_TIPO[pedido] === "Filme" ? "Filmes lançados no Brasil, no cinema ou no streaming." : "Séries pela primeira exibição."} Dados do TMDB.{" "}
        <Link href="/catalogo" className="text-accent-text underline-offset-4 hover:underline">
          Voltar ao Museion
        </Link>
      </p>
    </>
  );
}
