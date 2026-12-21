import type { Metadata } from "next";
import { notFound } from "next/navigation";
import { Suspense, cache } from "react";
import { Capa } from "@/components/capa";
import { EstadoVazio } from "@/components/estado-vazio";
import { apiDaRequisicao } from "@/lib/api/client";
import type { Anotacoes } from "@/lib/anotacoes";
import type { Registro } from "@/lib/biblioteca";
import {
  ROTULO_PAPEL,
  ROTULO_SITUACAO,
  formatarAno,
  formatarDuracao,
  inteiro,
  plural,
  type ObraDetalhe,
  type PapelCredito,
} from "@/lib/obras";
import { EditorCapa } from "./editor-capa";
import { MeuRegistro } from "./meu-registro";

const UUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

/** Uma ida à API por requisição, compartilhada entre a página e o título da aba. */
const obterObra = cache(async (id: string): Promise<ObraDetalhe | "nao_encontrada" | "indisponivel"> => {
  if (!UUID.test(id)) return "nao_encontrada";
  const api = await apiDaRequisicao();
  const resposta = await api.GET("/v1/obras/{id}", { params: { path: { id } } }).catch(() => null);
  if (resposta?.data) return resposta.data;
  return resposta?.response.status === 404 ? "nao_encontrada" : "indisponivel";
});

/** Anotações da pessoa na obra; null se ela não está na biblioteca ou a API não respondeu. */
async function obterAnotacoes(obraId: string): Promise<Anotacoes | null> {
  const api = await apiDaRequisicao();
  const resposta = await api.GET("/v1/obras/{obraId}/anotacoes", { params: { path: { obraId } } }).catch(() => null);
  return resposta?.data ?? null;
}

/** O registro da pessoa para a obra; null se ela ainda não está na biblioteca. */
async function obterRegistro(obraId: string): Promise<Registro | null | "indisponivel"> {
  const api = await apiDaRequisicao();
  const resposta = await api.GET("/v1/obras/{obraId}/registro", { params: { path: { obraId } } }).catch(() => null);
  if (resposta?.data) return resposta.data;
  return resposta?.response.status === 404 ? null : "indisponivel";
}

export async function generateMetadata({ params }: PageProps<"/obras/[id]">): Promise<Metadata> {
  const obra = await obterObra((await params).id);
  return { title: typeof obra === "string" ? "Obra" : obra.titulo };
}

/** Página da obra (docs/03 §2.5): cabeçalho e "na minha biblioteca". Progresso, nota e anotações chegam nas próximas entregas. */
export default function PaginaObra({ params, searchParams }: PageProps<"/obras/[id]">) {
  return (
    <Suspense fallback={<EsqueletoCabecalho />}>
      <ConteudoObra params={params} searchParams={searchParams} />
    </Suspense>
  );
}

async function ConteudoObra({ params, searchParams }: Pick<PageProps<"/obras/[id]">, "params" | "searchParams">) {
  const { id } = await params;
  const erroCapa = (await searchParams).capa === "erro";
  const [obra, registro, anotacoes] = await Promise.all([obterObra(id), obterRegistro(id), obterAnotacoes(id)]);
  if (obra === "nao_encontrada") notFound();
  if (obra === "indisponivel") {
    return (
      <EstadoVazio icone="erro" titulo="O acervo está fora do ar">
        Não foi possível carregar esta obra agora. Tente novamente em instantes.
      </EstadoVazio>
    );
  }

  return <CabecalhoObra obra={obra} registro={registro} anotacoes={anotacoes} erroCapa={erroCapa} />;
}

function CabecalhoObra({
  obra,
  registro,
  anotacoes,
  erroCapa,
}: {
  obra: ObraDetalhe;
  registro: Registro | null | "indisponivel";
  anotacoes: Anotacoes | null;
  /** O cadastro criou a obra, mas a capa escolhida não passou. */
  erroCapa: boolean;
}) {
  const ano = formatarAno(obra.ano);
  const medidas = descreverMedidas(obra);
  const creditosPorPapel = agruparCreditos(obra);
  const isbn = obra.idsExternos.find((i) => i.fonte === "isbn")?.valor;

  return (
    <article className="flex flex-col gap-8">
      <header className="flex flex-col gap-6 sm:flex-row sm:items-start">
        <div className="flex w-40 shrink-0 flex-col items-center gap-3 self-center sm:self-start">
          <Capa imagem={obra.capa} tipo={obra.tipo} sizes="(min-width: 640px) 10rem, 8rem" prioridade className="w-32 sm:w-40" />
          {erroCapa && obra.capa === null && (
            <p role="alert" className="text-xs text-danger">
              A obra foi cadastrada, mas a capa não. Tente enviar de novo.
            </p>
          )}
          {obra.podeEditarCapa && <EditorCapa obraId={obra.id} temCapa={obra.capa !== null} />}
        </div>

        <div className="flex min-w-0 flex-col gap-3">
          {obra.statusValidacao === "pendente" && (
            <p className="w-fit rounded-full border border-accent/50 px-3 py-1 text-xs text-accent-text">
              Aguardando validação · visível só para você
            </p>
          )}
          <div className="flex flex-col gap-1">
            <h1 className="font-literaria text-3xl leading-tight text-text text-balance sm:text-4xl">{obra.titulo}</h1>
            {(obra.tituloOriginal || ano) && (
              <p className="text-text-secondary">
                {obra.tituloOriginal && <span lang="und">{obra.tituloOriginal}</span>}
                {obra.tituloOriginal && ano && " · "}
                {ano}
              </p>
            )}
          </div>

          {creditosPorPapel.length > 0 && (
            <dl className="grid grid-cols-[auto_1fr] gap-x-4 gap-y-1 text-sm">
              {creditosPorPapel.map(([papel, nomes]) => (
                <div key={papel} className="contents">
                  <dt className="text-text-secondary">{ROTULO_PAPEL[papel]}</dt>
                  <dd className="text-text">{nomes.join(", ")}</dd>
                </div>
              ))}
            </dl>
          )}

          {medidas.length > 0 && <p className="text-sm text-text-secondary">{medidas.join(" · ")}</p>}

          {obra.generos.length > 0 && (
            <ul className="flex flex-wrap gap-2" aria-label="Gêneros">
              {obra.generos.map((g) => (
                <li key={g.slug} className="rounded-full border border-border px-3 py-1 text-xs text-text-secondary">
                  {g.nome}
                </li>
              ))}
            </ul>
          )}
        </div>
      </header>

      {registro === "indisponivel" ? (
        <p role="status" className="max-w-prose rounded-md border border-border px-4 py-3 text-sm text-text-secondary">
          Não foi possível carregar o seu registro desta obra agora. Recarregue a página em instantes.
        </p>
      ) : (
        <MeuRegistro
          titulo={obra.titulo}
          key={registro?.atualizadoEm ?? "sem-registro"}
          obraId={obra.id}
          tipo={obra.tipo}
          temporadas={obra.temporadas.map((t) => ({ numero: inteiro(t.numero) ?? 0, totalEpisodios: inteiro(t.totalEpisodios) ?? 0 }))}
          situacao={obra.situacaoPublicacao ?? null}
          inicial={registro}
          anotacoes={anotacoes}
        />
      )}

      {obra.sinopse && (
        <section aria-labelledby="titulo-sinopse" className="flex max-w-prose flex-col gap-2">
          <h2 id="titulo-sinopse" className="wordmark text-base text-text">
            Sinopse
          </h2>
          <p className="whitespace-pre-line font-literaria text-lg leading-relaxed text-text">{obra.sinopse}</p>
        </section>
      )}

      {obra.temporadas.length > 0 && (
        <section aria-labelledby="titulo-temporadas" className="flex max-w-prose flex-col gap-2">
          <h2 id="titulo-temporadas" className="wordmark text-base text-text">
            Temporadas
          </h2>
          <ol className="divide-y divide-border rounded-md border border-border">
            {obra.temporadas.map((t) => {
              const episodios = inteiro(t.totalEpisodios) ?? 0;
              const duracao = inteiro(t.duracaoMediaEpisodioMin);
              return (
                <li key={String(t.numero)} className="flex justify-between gap-4 px-4 py-2.5 text-sm">
                  <span className="text-text">
                    Temporada {String(t.numero)}
                    {t.titulo && <span className="text-text-secondary"> · {t.titulo}</span>}
                  </span>
                  <span className="text-text-secondary">
                    {plural(episodios, "episódio", "episódios")}
                    {duracao && ` · ~${duracao} min`}
                  </span>
                </li>
              );
            })}
          </ol>
        </section>
      )}

      {isbn && <p className="text-xs text-text-tertiary">ISBN {isbn}</p>}
      <Origem obra={obra} />
    </article>
  );
}

function descreverMedidas(obra: ObraDetalhe): string[] {
  const medidas: string[] = [];
  const paginas = inteiro(obra.totalPaginas);
  const duracao = inteiro(obra.duracaoMin);
  if (paginas) medidas.push(plural(paginas, "página", "páginas"));
  if (duracao) medidas.push(formatarDuracao(duracao));
  if (obra.tipo === "serie") {
    medidas.push(plural(obra.temporadas.length, "temporada", "temporadas"));
    medidas.push(plural(inteiro(obra.totalEpisodios) ?? 0, "episódio", "episódios"));
  }
  if (obra.situacaoPublicacao) medidas.push(ROTULO_SITUACAO[obra.situacaoPublicacao]);
  return medidas;
}

/** Créditos agrupados por papel, na ordem em que o primeiro de cada papel aparece. */
function agruparCreditos(obra: ObraDetalhe): [PapelCredito, string[]][] {
  const grupos = new Map<PapelCredito, string[]>();
  for (const c of obra.creditos) {
    grupos.set(c.papel, [...(grupos.get(c.papel) ?? []), c.nome]);
  }
  return [...grupos];
}

function EsqueletoCabecalho() {
  return (
    <div className="flex flex-col gap-6 sm:flex-row" aria-hidden>
      <div className="aspect-[2/3] w-32 animate-pulse self-center rounded-md bg-surface sm:w-40" />
      <div className="flex flex-1 flex-col gap-3">
        <div className="h-10 w-2/3 animate-pulse rounded bg-surface" />
        <div className="h-4 w-1/3 animate-pulse rounded bg-surface" />
        <div className="h-4 w-1/2 animate-pulse rounded bg-surface" />
      </div>
    </div>
  );
}

/** De onde vieram os dados, com link para a página da obra na fonte (atribuição pedida pelos termos). */
function Origem({ obra }: { obra: ObraDetalhe }) {
  const tmdb = obra.idsExternos.find((i) => i.fonte === "tmdb")?.valor;
  const openLibrary = obra.idsExternos.find((i) => i.fonte === "open_library")?.valor;
  const fonte = tmdb
    ? { nome: "TMDB", url: `https://www.themoviedb.org/${tmdb.replace("filme/", "movie/").replace("serie/", "tv/")}` }
    : openLibrary
      ? { nome: "Open Library", url: `https://openlibrary.org/works/${openLibrary}` }
      : null;
  if (!fonte) return null;
  return (
    <p className="text-xs text-text-tertiary">
      Dados e capa:{" "}
      <a href={fonte.url} target="_blank" rel="noreferrer" className="underline-offset-4 hover:text-text-secondary hover:underline">
        {fonte.nome}
      </a>{" "}
      ·{" "}
      <a href="/configuracoes#creditos" className="underline-offset-4 hover:text-text-secondary hover:underline">
        créditos
      </a>
    </p>
  );
}
