"use server";

import { apiDaRequisicao } from "@/lib/api/client";
import type { TipoObra } from "@/lib/obras";
import type { Pergaminho } from "@/lib/tempo";

/** Um ano do Pergaminho, para o "carregar ano anterior". Nulo se a API não respondeu. */
export async function carregarAno(ano: number, acervo: TipoObra | null): Promise<Pergaminho | null> {
  const api = await apiDaRequisicao();
  const resposta = await api
    .GET("/v1/pergaminho", { params: { query: { ano, acervo: acervo ?? undefined } } })
    .catch(() => null);
  return resposta?.data ?? null;
}
