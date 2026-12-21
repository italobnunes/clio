import type { components } from "@/lib/api/schema";
import type { TipoObra } from "@/lib/obras";

export type Pergaminho = components["schemas"]["PergaminhoResposta"];
export type EntradaPergaminho = components["schemas"]["EntradaPergaminhoResposta"];
export type Clepsidra = components["schemas"]["ClepsidraResposta"];
export type TotalAcervo = components["schemas"]["TotalAcervoResposta"];

const MESES = [
  "Janeiro", "Fevereiro", "Março", "Abril", "Maio", "Junho",
  "Julho", "Agosto", "Setembro", "Outubro", "Novembro", "Dezembro",
];

export type GrupoMes = {
  /** "2020-03" ou "2020" para o que só tem o ano. */
  chave: string;
  titulo: string;
  entradas: EntradaPergaminho[];
};

/**
 * Agrupa as entradas de um ano por mês, na ordem em que a API as manda (mais recente primeiro).
 * O que só tem o ano fica num grupo próprio no fim: "Em algum momento de 2019".
 */
export function agruparPorMes(ano: number, entradas: EntradaPergaminho[]): GrupoMes[] {
  const grupos: GrupoMes[] = [];
  for (const entrada of entradas) {
    const [, mes] = entrada.data.valor.split("-").map(Number);
    const chave = entrada.data.precisao === "ano" ? String(ano) : `${ano}-${String(mes).padStart(2, "0")}`;
    const titulo = entrada.data.precisao === "ano" ? `Em algum momento de ${ano}` : MESES[mes - 1];
    const ultimo = grupos.at(-1);
    if (ultimo?.chave === chave) ultimo.entradas.push(entrada);
    else grupos.push({ chave, titulo, entradas: [entrada] });
  }
  return grupos;
}

/** "12 mar" para quem tem dia; "mar" para quem só tem o mês; nada para o ano. */
export function rotuloDia(entrada: EntradaPergaminho): string | null {
  if (entrada.data.precisao !== "dia") return null;
  const [, mes, dia] = entrada.data.valor.split("-").map(Number);
  return `${dia} ${MESES[mes - 1].slice(0, 3).toLowerCase()}`;
}

/** Progresso da meta entre 0 e 1 (passa de 1 quando a meta foi superada). */
export function fracaoMeta(total: TotalAcervo): number | null {
  const meta = total.meta === null || total.meta === undefined ? null : Number(total.meta);
  if (!meta) return null;
  return Number(total.concluidos) / meta;
}

/**
 * Acervos com meta, do maior progresso relativo para o menor: o primeiro é o recipiente
 * principal da Clepsidra (docs/04 §7).
 */
export function comMeta(clepsidra: Clepsidra): TotalAcervo[] {
  return clepsidra.acervos
    .filter((a) => fracaoMeta(a) !== null)
    .sort((a, b) => (fracaoMeta(b) ?? 0) - (fracaoMeta(a) ?? 0));
}

export function hrefPergaminho(acervo: TipoObra | null, ano?: number | null) {
  const q = new URLSearchParams();
  if (acervo) q.set("acervo", acervo);
  if (ano) q.set("ano", String(ano));
  const s = q.toString();
  return s ? `/pergaminho?${s}` : "/pergaminho";
}

const UNIDADES: Record<TipoObra, [string, string]> = {
  livro: ["livro", "livros"],
  filme: ["filme", "filmes"],
  serie: ["série", "séries"],
};

/** 1 → "livro"; 3 → "livros". Acervos novos sem nome definido caem no código. */
export function unidade(tipo: TipoObra, quantidade: number): string {
  const nomes = UNIDADES[tipo];
  if (!nomes) return tipo;
  return quantidade === 1 ? nomes[0] : nomes[1];
}
