"use server";

import { apiDaRequisicao, type ProblemaDaApi } from "@/lib/api/client";
import type { TipoObra } from "@/lib/obras";

export type ResultadoMeta = { ok: true } | { ok: false; mensagem: string };

/** Define a meta do acervo no ano (alvo nulo tira a meta). */
export async function salvarMeta(ano: number, acervo: TipoObra, alvo: number | null): Promise<ResultadoMeta> {
  const api = await apiDaRequisicao();
  const params = { path: { ano, acervo } };
  const resposta = await (alvo === null
    ? api.DELETE("/v1/metas/{ano}/{acervo}", { params })
    : api.PUT("/v1/metas/{ano}/{acervo}", { params, body: { alvo } })
  ).catch(() => null);
  if (!resposta) return { ok: false, mensagem: "Não foi possível falar com o servidor agora. Tente novamente." };
  if (resposta.data) return { ok: true };

  const problema = (resposta.error ?? {}) as ProblemaDaApi;
  const detalhe = problema.errors ? Object.values(problema.errors).flat()[0] : null;
  return { ok: false, mensagem: detalhe ?? problema.title ?? "Não foi possível salvar a meta." };
}
