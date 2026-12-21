import type { components } from "@/lib/api/schema";
import type { TipoObra } from "@/lib/obras";

export type Registro = components["schemas"]["RegistroResposta"];
export type Ciclo = components["schemas"]["CicloResposta"];
export type EventoStatus = components["schemas"]["EventoStatusResposta"];
export type StatusRegistro = components["schemas"]["StatusRegistro"];
export type PrecisaoData = components["schemas"]["PrecisaoData"];
export type DataAproximada = { valor: string; precisao: PrecisaoData };

/** Rótulos dos status (docs/04 §1.1). */
export const ROTULO_STATUS: Record<StatusRegistro, string> = {
  desejado: "Desejado",
  em_curso: "Em curso",
  em_pausa: "Em pausa",
  concluido: "Concluído",
  abandonado: "Abandonado",
};

/** Verbos de cada acervo: "ler" para livros, "assistir" para filmes e séries. */
export type Verbos = {
  quero: string;
  estou: string;
  ja: string;
  comecar: string;
  deNovo: string;
  /** "leitura" / "vez": "2ª leitura", "2ª vez". */
  ciclo: string;
};

const LER: Verbos = {
  quero: "Quero ler",
  estou: "Estou lendo",
  ja: "Já li",
  comecar: "Começar a ler",
  deNovo: "Ler de novo",
  ciclo: "leitura",
};

const ASSISTIR: Verbos = {
  quero: "Quero assistir",
  estou: "Estou assistindo",
  ja: "Já assisti",
  comecar: "Começar a assistir",
  deNovo: "Assistir de novo",
  ciclo: "vez",
};

export function verbosDo(tipo: TipoObra): Verbos {
  return tipo === "livro" ? LER : ASSISTIR;
}

/** 2 → "2ª leitura". */
export function nomeCiclo(numero: number | string, verbos: Verbos) {
  return `${String(numero)}ª ${verbos.ciclo}`;
}

const MESES = ["jan", "fev", "mar", "abr", "mai", "jun", "jul", "ago", "set", "out", "nov", "dez"];
const MESES_EXTENSO = [
  "janeiro", "fevereiro", "março", "abril", "maio", "junho",
  "julho", "agosto", "setembro", "outubro", "novembro", "dezembro",
];

/** { 2019-05-01, mes } → "maio de 2019"; dia → "12 mai 2024"; ano → "2019". */
export function formatarData(data: DataAproximada): string {
  const [ano, mes, dia] = data.valor.split("-").map(Number);
  switch (data.precisao) {
    case "ano":
      return String(ano);
    case "mes":
      return `${MESES_EXTENSO[mes - 1]} de ${ano}`;
    default:
      return `${dia} ${MESES[mes - 1]} ${ano}`;
  }
}

const DATA_HORA = new Intl.DateTimeFormat("pt-BR", { dateStyle: "medium", timeStyle: "short" });

export function formatarMomento(iso: string) {
  return DATA_HORA.format(new Date(iso));
}

/** Hoje no calendário local, no formato AAAA-MM-DD. */
export function hojeIso() {
  const d = new Date();
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, "0")}-${String(d.getDate()).padStart(2, "0")}`;
}

/**
 * As datas do ciclo, sem repetir o status (que aparece ao lado):
 * "de 3 mar 2024 a 12 mai 2024", "terminou em 2019", "desde 12 dez 2026"…
 */
export function descreverCiclo(ciclo: Ciclo): string {
  const inicio = ciclo.inicio ? formatarData(ciclo.inicio) : null;
  const fim = ciclo.fim ? formatarData(ciclo.fim) : null;
  switch (ciclo.status) {
    case "concluido":
      if (inicio && fim && inicio !== fim) return `de ${inicio} a ${fim}`;
      return fim ? `terminou em ${fim}` : "terminou";
    case "desejado":
      return "ainda não começou";
    case "em_curso":
      return inicio ? `desde ${inicio}` : "sem data de início";
    default:
      return inicio ? `começou em ${inicio}` : "não chegou a começar";
  }
}

export type Progresso = components["schemas"]["ProgressoResposta"];
export type PontoRitmo = components["schemas"]["PontoRitmoResposta"];
export type ModoProgresso = components["schemas"]["ModoProgresso"];
export type Episodio = components["schemas"]["EpisodioResposta"];
/** Temporadas da obra, para "+1 episódio" e "temporada inteira". */
export type TemporadaSimples = { numero: number; totalEpisodios: number };

export const ROTULO_MODO: Record<ModoProgresso, string> = {
  paginas: "Páginas",
  percentual: "%",
  minutos: "Minutos",
  episodios: "Episódios",
};

/** A API serializa inteiros como número (e aceita texto). */
export function numero(valor: number | string | null | undefined): number | null {
  if (valor === null || valor === undefined || valor === "") return null;
  const n = Number(valor);
  return Number.isFinite(n) ? n : null;
}

/** 65 → "1 h 05"; 47 → "47 min". */
export function formatarMinutos(minutos: number): string {
  const h = Math.floor(minutos / 60);
  const m = minutos % 60;
  return h === 0 ? `${m} min` : `${h} h ${String(m).padStart(2, "0")}`;
}

export function formatarEpisodio(e: Episodio): string {
  return `T${String(e.temporada)} E${String(e.episodio).padStart(2, "0")}`;
}

/** Valor de um ponto na unidade do modo: "p. 140", "75%", "1 h 05", "ep. 7". */
export function formatarValor(modo: ModoProgresso, valor: number, curto = false): string {
  switch (modo) {
    case "paginas":
      return `p. ${valor.toLocaleString("pt-BR")}`;
    case "percentual":
      return `${valor}%`;
    case "minutos":
      return formatarMinutos(valor);
    default:
      if (curto) return `${valor} ep.`;
      return `${valor} ${valor === 1 ? "episódio" : "episódios"}`;
  }
}

/** Uma linha sobre onde a pessoa está: "p. 140 de 200", "T2 E07 · 12 de 18 episódios"… */
export function descreverProgresso(p: Progresso): string {
  const valor = numero(p.valor) ?? 0;
  const total = numero(p.total);
  switch (p.modo) {
    case "episodios": {
      const visto = p.ultimo ? `Viu até ${formatarEpisodio(p.ultimo)}` : "Nenhum episódio visto";
      return total ? `${visto} · ${valor} de ${total} episódios` : visto;
    }
    case "minutos":
      return total ? `${formatarMinutos(valor)} de ${formatarMinutos(total)}` : `${formatarMinutos(valor)} ouvidos`;
    case "percentual":
      return `${valor}%`;
    default:
      return total ? `p. ${valor.toLocaleString("pt-BR")} de ${total.toLocaleString("pt-BR")}` : `p. ${valor.toLocaleString("pt-BR")}`;
  }
}

/** Fração concluída (0–1), quando o total é conhecido. */
export function fracao(p: Progresso): number | null {
  const total = numero(p.total);
  if (!total) return null;
  return Math.min(1, (numero(p.valor) ?? 0) / total);
}

/** Número absoluto do último episódio da temporada (T1 com 8 → 8; T2 com 10 → 18). */
export function fimDaTemporada(temporadas: TemporadaSimples[], numeroTemporada: number): number {
  let soma = 0;
  for (const t of temporadas) {
    soma += t.totalEpisodios;
    if (t.numero === numeroTemporada) return soma;
  }
  return soma;
}

/** T2 E03 → número absoluto do episódio. */
export function episodioAbsoluto(temporadas: TemporadaSimples[], numeroTemporada: number, episodio: number): number {
  let antes = 0;
  for (const t of temporadas) {
    if (t.numero === numeroTemporada) return antes + episodio;
    antes += t.totalEpisodios;
  }
  return antes;
}

/** "1:05", "65" ou "1h05" → 65 minutos. Nulo se não der para ler. */
export function lerMinutos(texto: string): number | null {
  const t = texto.trim().toLowerCase().replace(/\s/g, "");
  const hm = /^(\d{1,3})(?::|h)(\d{1,2})?(?:min)?$/.exec(t);
  if (hm) return Number(hm[1]) * 60 + Number(hm[2] ?? 0);
  const m = /^(\d{1,5})(?:min)?$/.exec(t);
  return m ? Number(m[1]) : null;
}

// ---------- Biblioteca de Alexandria (1.6) ----------

export type PaginaBiblioteca = components["schemas"]["BibliotecaResposta"];
export type ItemBiblioteca = components["schemas"]["ItemBibliotecaResposta"];
export type ObraItem = components["schemas"]["ObraItemResposta"];

/** Abas na ordem de docs/03 §2.1. */
export const ABAS: StatusRegistro[] = ["em_curso", "em_pausa", "desejado", "concluido", "abandonado"];

export const ROTULO_ABA: Record<StatusRegistro, string> = {
  em_curso: "Em curso",
  em_pausa: "Em pausa",
  desejado: "Desejados",
  concluido: "Concluídos",
  abandonado: "Abandonados",
};

export type Vista = "grade" | "lista";
export type Ordem = "recentes" | "titulo" | "nota";

/** Opções do filtro de nota: a nota mínima (5 = aclamados). */
export const NOTAS_MINIMAS = [5, 4, 3, 2, 1] as const;

/** Estado da biblioteca na URL: compartilhável, e o voltar do navegador desfaz um filtro. */
export type FiltrosBiblioteca = {
  acervo: TipoObra | null;
  status: StatusRegistro | null;
  genero: string | null;
  ano: number | null;
  /** Nota mínima (0,5 a 5). */
  nota: number | null;
  /** Uma tag de onde consumiu, em qualquer ciclo. */
  consumo: string | null;
  favoritos: boolean;
  ordem: Ordem;
  vista: Vista;
  pagina: number;
};

type Busca = Record<string, string | string[] | undefined>;

function um(valor: string | string[] | undefined): string | null {
  const v = Array.isArray(valor) ? valor[0] : valor;
  return v && v.trim() !== "" ? v : null;
}

export function lerFiltros(busca: Busca, acervos: TipoObra[]): FiltrosBiblioteca {
  const acervo = um(busca.acervo);
  const status = um(busca.status);
  const ano = Number(um(busca.ano));
  const pagina = Number(um(busca.pagina));
  const nota = Number(um(busca.nota));
  const ordem = um(busca.ordem);
  return {
    acervo: acervos.includes(acervo as TipoObra) ? (acervo as TipoObra) : null,
    status: ABAS.includes(status as StatusRegistro) ? (status as StatusRegistro) : null,
    genero: um(busca.genero),
    ano: Number.isInteger(ano) && ano !== 0 ? ano : null,
    nota: nota >= 0.5 && nota <= 5 && Number.isInteger(nota * 2) ? nota : null,
    consumo: um(busca.consumo),
    favoritos: um(busca.favoritos) === "1",
    ordem: ordem === "titulo" || ordem === "nota" ? ordem : "recentes",
    vista: um(busca.vista) === "lista" ? "lista" : "grade",
    pagina: Number.isInteger(pagina) && pagina > 1 ? pagina : 1,
  };
}

/** Monta o endereço da biblioteca, omitindo o que é padrão. Trocar um filtro volta à página 1. */
export function hrefBiblioteca(filtros: FiltrosBiblioteca, mudancas: Partial<FiltrosBiblioteca> = {}): string {
  const f = { ...filtros, pagina: 1, ...mudancas };
  const q = new URLSearchParams();
  if (f.acervo) q.set("acervo", f.acervo);
  if (f.status) q.set("status", f.status);
  if (f.genero) q.set("genero", f.genero);
  if (f.ano !== null) q.set("ano", String(f.ano));
  if (f.nota !== null) q.set("nota", String(f.nota));
  if (f.consumo) q.set("consumo", f.consumo);
  if (f.favoritos) q.set("favoritos", "1");
  if (f.ordem !== "recentes") q.set("ordem", f.ordem);
  if (f.vista !== "grade") q.set("vista", f.vista);
  if (f.pagina > 1) q.set("pagina", String(f.pagina));
  const texto = q.toString();
  return texto ? `/?${texto}` : "/";
}

export function temporadasDe(obra: ObraItem): TemporadaSimples[] {
  return obra.temporadas.map((t) => ({ numero: Number(t.numero), totalEpisodios: Number(t.totalEpisodios) }));
}
