"use server";

import { redirect } from "next/navigation";
import { apiDaRequisicao, type ProblemaDaApi } from "@/lib/api/client";
import type { FonteExterna } from "@/lib/obras";
import { importarObra } from "../_catalogo/acoes";

/** A obra escolhida na busca: uma do Clio, ou uma de catálogo externo (trazida no momento). */
export type AlvoMarcante = { obraId: string } | { fonte: FonteExterna; idExterno: string };

export type ResultadoMarcante = { ok: true; obraId: string; jaEstava: boolean } | { ok: false; mensagem: string };

/**
 * Onboarding (docs/03 §2.10): uma obra que marcou a pessoa entra na biblioteca já concluída,
 * com o ano como data aproximada (docs/04 §3, "qualquer estado → concluído direto").
 */
export async function adicionarMarcante(alvo: AlvoMarcante, ano: number, chave: string): Promise<ResultadoMarcante> {
  let obraId: string;
  if ("obraId" in alvo) {
    obraId = alvo.obraId;
  } else {
    const importada = await importarObra(alvo.fonte, alvo.idExterno, `${chave}:importar`);
    if (!importada.ok) return importada;
    obraId = importada.obraId;
  }

  const api = await apiDaRequisicao();
  const resposta = await api
    .POST("/v1/registros", {
      params: { header: { "Idempotency-Key": chave } },
      body: { obraId, status: "concluido", data: { valor: `${ano}-01-01`, precisao: "ano" } },
    })
    .catch(() => null);
  if (!resposta) return { ok: false, mensagem: "Não foi possível falar com o servidor agora. Tente novamente em instantes." };
  if (resposta.data) return { ok: true, obraId, jaEstava: false };

  const problema = (resposta.error ?? {}) as ProblemaDaApi;
  switch (resposta.response.status) {
    case 401:
      redirect("/entrar");
    case 409:
      if (problema.codigo === "registro_existente") return { ok: true, obraId, jaEstava: true };
      return { ok: false, mensagem: problema.title ?? "Tente novamente em instantes." };
    case 400:
      return { ok: false, mensagem: Object.values(problema.errors ?? {})[0]?.[0] ?? "Confira o ano." };
    default:
      return { ok: false, mensagem: "Algo deu errado. Tente novamente." };
  }
}

/** Fecha as boas-vindas (concluídas ou puladas) e abre a biblioteca. */
export async function concluirOnboarding() {
  const api = await apiDaRequisicao();
  await api.POST("/v1/eu/onboarding/concluir").catch(() => null);
  redirect("/");
}
