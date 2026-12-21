import type { components } from "@/lib/api/schema";

export type Imagem = components["schemas"]["ImagemResposta"];

/** Mesmos limites da API (docs/10 §3.6): conferidos antes, para não enviar à toa. */
export const TIPOS_IMAGEM = ["image/jpeg", "image/png", "image/webp"] as const;
export const TAMANHO_MAXIMO_IMAGEM = 5 * 1024 * 1024;

/** Por que o arquivo não serve, ou null se serve. */
export function validarArquivoImagem(arquivo: File): string | null {
  if (!(TIPOS_IMAGEM as readonly string[]).includes(arquivo.type)) return "Escolha uma imagem JPEG, PNG ou WebP.";
  if (arquivo.size === 0) return "O arquivo está vazio.";
  if (arquivo.size > TAMANHO_MAXIMO_IMAGEM) return "A imagem pode ter até 5 MB.";
  return null;
}

/** srcset das variantes (por largura), para o navegador escolher conforme o tamanho e a densidade da tela. */
export function srcSet(imagem: Imagem): string {
  return imagem.variantes.map((v) => `${v.url} ${Number(v.largura)}w`).join(", ");
}
