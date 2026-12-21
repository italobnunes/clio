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
