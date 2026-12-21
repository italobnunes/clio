import "server-only";
import { apiDaRequisicao } from "@/lib/api/client";
import type { FiltrosBiblioteca, PaginaBiblioteca, StatusRegistro } from "@/lib/biblioteca";

/** Uma aba da biblioteca. Nulo se a API não respondeu. */
export async function listarBiblioteca(
  filtros: Pick<FiltrosBiblioteca, "acervo" | "genero" | "ano" | "ordem" | "pagina">,
  status: StatusRegistro,
  tamanho?: number,
): Promise<PaginaBiblioteca | null> {
  const api = await apiDaRequisicao();
  const resposta = await api
    .GET("/v1/biblioteca", {
      params: {
        query: {
          acervo: filtros.acervo ?? undefined,
          status,
          genero: filtros.genero ?? undefined,
          ano: filtros.ano ?? undefined,
          ordem: filtros.ordem,
          pagina: filtros.pagina,
          tamanho,
        },
      },
    })
    .catch(() => null);
  return resposta?.data ?? null;
}

export function contagemDe(pagina: PaginaBiblioteca, status: StatusRegistro): number {
  return Number(pagina.contagem.find((c) => c.status === status)?.total ?? 0);
}
