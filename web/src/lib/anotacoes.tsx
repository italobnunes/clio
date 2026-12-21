import type { ReactNode } from "react";
import type { components } from "@/lib/api/schema";
import { formatarEpisodio, formatarMinutos } from "@/lib/biblioteca";

export type Anotacao = components["schemas"]["AnotacaoResposta"];
export type Anotacoes = components["schemas"]["AnotacoesResposta"];
export type Ancora = components["schemas"]["AncoraResposta"];
export type ModoSpoiler = components["schemas"]["ModoSpoiler"];
export type TipoAnotacao = components["schemas"]["TipoAnotacao"];

/** Limites de [D13]. */
export const LIMITE_TEXTO: Record<TipoAnotacao, number> = { durante: 1_000, final: 5_000 };

export const ROTULO_MODO_SPOILER: Record<ModoSpoiler, { titulo: string; descricao: string }> = {
  auto_concluidas: {
    titulo: "Revelar nas obras que concluí",
    descricao: "Spoilers ficam selados enquanto você não termina a obra. É o padrão.",
  },
  sempre_ocultar: {
    titulo: "Sempre ocultar",
    descricao: "Tudo o que é spoiler ou está à frente do seu ponto fica selado, mesmo em obras concluídas.",
  },
  nunca_ocultar: {
    titulo: "Nunca ocultar",
    descricao: "Nada fica selado.",
  },
};

/** "p. 140", "45%", "1 h 05", "T2 E05". */
export function formatarAncora(ancora: Ancora): string {
  const valor = Number(ancora.valor);
  switch (ancora.modo) {
    case "paginas":
      return `p. ${valor.toLocaleString("pt-BR")}`;
    case "percentual":
      return `${valor}%`;
    case "minutos":
      return formatarMinutos(valor);
    default:
      return ancora.episodio ? formatarEpisodio(ancora.episodio) : `ep. ${valor}`;
  }
}

// ---------- Markdown básico (docs/04 §3): negrito, itálico e citação ----------

const INLINE = /(\*\*[^*\n]+?\*\*|\*[^*\s\n](?:[^*\n]*?[^*\s\n])?\*|_[^_\s\n](?:[^_\n]*?[^_\s\n])?_)/g;

function inline(texto: string, chave: string): ReactNode[] {
  return texto.split(INLINE).map((parte, i) => {
    const k = `${chave}-${i}`;
    if (parte.startsWith("**") && parte.endsWith("**") && parte.length > 4) return <strong key={k}>{parte.slice(2, -2)}</strong>;
    if ((parte.startsWith("*") && parte.endsWith("*")) || (parte.startsWith("_") && parte.endsWith("_"))) {
      if (parte.length > 2) return <em key={k}>{parte.slice(1, -1)}</em>;
    }
    return parte;
  });
}

function linhas(texto: string, chave: string): ReactNode[] {
  return texto.split("\n").flatMap((linha, i) => (i === 0 ? inline(linha, `${chave}-${i}`) : [<br key={`${chave}-br${i}`} />, ...inline(linha, `${chave}-${i}`)]));
}

/**
 * Renderiza o markdown básico como elementos React: o texto nunca vira HTML, então não há
 * como injetar marcação. Parágrafos separados por linha em branco; linhas com "> " são citação.
 */
export function renderizarMarkdown(texto: string): ReactNode {
  return texto
    .replace(/\r\n/g, "\n")
    .split(/\n{2,}/)
    .map((bloco, i) => {
      const linhasDoBloco = bloco.split("\n");
      if (linhasDoBloco.every((l) => l.startsWith(">"))) {
        const citado = linhasDoBloco.map((l) => l.replace(/^>\s?/, "")).join("\n");
        return (
          <blockquote key={i} className="border-l-2 border-accent/60 pl-3 text-text-secondary italic">
            {linhas(citado, `q${i}`)}
          </blockquote>
        );
      }
      return <p key={i}>{linhas(bloco, `p${i}`)}</p>;
    });
}
