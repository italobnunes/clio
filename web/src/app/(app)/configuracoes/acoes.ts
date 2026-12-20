"use server";

import { apiDaRequisicao } from "@/lib/api/client";
import { gravarCookieTema } from "@/lib/sessao";
import { ehTema } from "@/lib/tema";

export type ResultadoTema = { ok: true } | { ok: false; mensagem: string };

/** Salva o tema na conta (vale em todos os dispositivos) e no cookie deste navegador. */
export async function salvarTema(tema: string): Promise<ResultadoTema> {
  if (!ehTema(tema)) return { ok: false, mensagem: "Tema inválido." };

  const api = await apiDaRequisicao();
  const { data } = await api.PUT("/v1/eu/preferencias", { body: { tema } }).catch(() => ({ data: undefined }));
  if (!data) return { ok: false, mensagem: "Não foi possível salvar o tema agora. Tente novamente." };

  await gravarCookieTema(data.tema);
  return { ok: true };
}
