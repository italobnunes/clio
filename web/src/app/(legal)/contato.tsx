import { LEGAL } from "@/lib/legal";

/** O e-mail de contato, ou um marcador visível enquanto o rascunho não tem um. */
export function Contato() {
  return LEGAL.contato ? <a href={`mailto:${LEGAL.contato}`}>{LEGAL.contato}</a> : <strong>[e-mail de contato]</strong>;
}

export function Responsavel() {
  return <strong>{LEGAL.responsavel || "[responsável pelo Clio]"}</strong>;
}
