"use server";

import { redirect } from "next/navigation";
import { apiDaRequisicao, type ProblemaDaApi } from "@/lib/api/client";
import type { FonteExterna } from "@/lib/obras";

export type ResultadoImportacao = { ok: true; obraId: string } | { ok: false; mensagem: string };

/**
 * Grava no catálogo do Clio a obra escolhida num resultado externo (docs/04 §6). Se ela já
 * tinha sido trazida antes, devolve a mesma obra.
 */
export async function importarObra(fonte: FonteExterna, idExterno: string, chave: string): Promise<ResultadoImportacao> {
  const api = await apiDaRequisicao();
  const resposta = await api
    .POST("/v1/obras/importar", { params: { header: { "Idempotency-Key": chave } }, body: { fonte, idExterno } })
    .catch(() => null);
  if (!resposta) return { ok: false, mensagem: "Não foi possível falar com o servidor agora. Tente novamente em instantes." };
  if (resposta.data) return { ok: true, obraId: resposta.data.id };

  const status = resposta.response.status;
  if (status === 401) redirect("/entrar");
  const problema = (resposta.error ?? {}) as ProblemaDaApi;
  return {
    ok: false,
    mensagem:
      status === 404
        ? "A fonte não encontrou esta obra. Cadastre à mão."
        : (problema.title ?? "Não foi possível trazer esta obra agora. Tente de novo ou cadastre à mão."),
  };
}
