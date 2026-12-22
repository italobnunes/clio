/**
 * Dados dos termos de uso e da política de privacidade (entrega 1.15). Rascunho: antes do beta,
 * preencher quem responde pelo Clio e o e-mail de contato, e revisar o texto (de preferência com
 * alguém da área jurídica). Enquanto CONTATO estiver vazio, as páginas mostram o aviso de rascunho.
 */
export const LEGAL = {
  /** Data da versão em vigor. Mudou o texto, muda a data (e avisa quem já tem conta). */
  versao: "2026-12-21",
  /** Pessoa ou empresa que responde pelo Clio (controladora dos dados, LGPD art. 5º, VI). */
  responsavel: "",
  /** E-mail para pedidos sobre dados pessoais e dúvidas sobre os termos. */
  contato: "",
} as const;

export const RASCUNHO = !LEGAL.responsavel || !LEGAL.contato;

export function dataPorExtenso(iso: string) {
  return new Date(`${iso}T12:00:00Z`).toLocaleDateString("pt-BR", { day: "numeric", month: "long", year: "numeric", timeZone: "UTC" });
}
