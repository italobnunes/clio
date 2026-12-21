import "server-only";
import { apiDaRequisicao } from "@/lib/api/client";
import type { Lancamentos, TipoObra } from "@/lib/obras";

/** Lançamentos do Museion (docs/03 §2.3); sem acervo, filmes e séries intercalados. Nulo se a API não respondeu. */
export async function listarLancamentos(acervo?: TipoObra): Promise<Lancamentos | null> {
  const api = await apiDaRequisicao();
  const resposta = await api.GET("/v1/museion/lancamentos", { params: { query: { acervo } } }).catch(() => null);
  return resposta?.data ?? null;
}
