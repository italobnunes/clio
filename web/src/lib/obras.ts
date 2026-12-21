import type { components } from "@/lib/api/schema";

export type TipoObra = components["schemas"]["TipoObra"];
export type PapelCredito = components["schemas"]["PapelCredito"];
export type SituacaoPublicacao = NonNullable<components["schemas"]["SituacaoPublicacao"]>;
export type Acervo = components["schemas"]["AcervoResposta"];
export type Genero = components["schemas"]["GeneroResposta"];
export type ObraDetalhe = components["schemas"]["ObraDetalheResposta"];
export type StatusValidacao = components["schemas"]["StatusValidacao"];
export type ObraResumo = components["schemas"]["ObraResumoResposta"];
export type Busca = components["schemas"]["BuscaResposta"];
export type ObraExterna = components["schemas"]["ObraExternaResposta"];
export type FonteExterna = components["schemas"]["FonteExterna"];

/** Nome de cada catálogo externo, para dizer de onde vem um resultado. */
export const ROTULO_FONTE: Partial<Record<FonteExterna, string>> = {
  tmdb: "TMDB",
  open_library: "Open Library",
  google_books: "Google Books",
};

/** Rótulos de exibição. Os códigos vêm da API (docs/07); aqui só o texto em pt-BR. */
export const ROTULO_PAPEL: Record<PapelCredito, string> = {
  autor: "Autoria",
  tradutor: "Tradução",
  ilustrador: "Ilustração",
  diretor: "Direção",
  roteirista: "Roteiro",
  criador: "Criação",
  elenco: "Elenco",
};

export const ROTULO_SITUACAO: Record<SituacaoPublicacao, string> = {
  em_andamento: "Em andamento",
  finalizada: "Finalizada",
  cancelada: "Cancelada",
  hiato: "Em hiato",
};

export const SITUACOES = Object.keys(ROTULO_SITUACAO) as SituacaoPublicacao[];

/** A API serializa inteiros como número (e aceita texto); normaliza para exibir. */
export function inteiro(valor: number | string | null | undefined): number | null {
  if (valor === null || valor === undefined || valor === "") return null;
  const n = Number(valor);
  return Number.isFinite(n) ? n : null;
}

/** -750 → "750 a.C."; anos d.C. ficam como estão. */
export function formatarAno(valor: number | string | null | undefined): string | null {
  const ano = inteiro(valor);
  if (ano === null) return null;
  return ano < 0 ? `${-ano} a.C.` : String(ano);
}

/** 113 → "1 h 53 min". */
export function formatarDuracao(minutos: number): string {
  const h = Math.floor(minutos / 60);
  const m = minutos % 60;
  if (h === 0) return `${m} min`;
  return m === 0 ? `${h} h` : `${h} h ${m} min`;
}

export function plural(n: number, singular: string, pluralForma: string) {
  return `${n.toLocaleString("pt-BR")} ${n === 1 ? singular : pluralForma}`;
}

/** Ex.: "Machado de Assis · 1899", para listas e avisos de duplicata. */
export function descreverResumo(obra: ObraResumo): string {
  return [obra.creditoPrincipal, formatarAno(obra.ano)].filter(Boolean).join(" · ");
}

export type Lancamento = components["schemas"]["LancamentoResposta"];
export type Lancamentos = components["schemas"]["LancamentosResposta"];

/** Nome curto do tipo de obra, para legendas ("Filme · 2026"). */
export const ROTULO_TIPO: Record<TipoObra, string> = { livro: "Livro", filme: "Filme", serie: "Série" };
