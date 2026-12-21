import "server-only";
import { cacheLife } from "next/cache";
import { api } from "@/lib/api/client";
import type { Acervo } from "@/lib/obras";

/**
 * Acervos disponíveis (lista aberta, docs/04 §10), vindos de /v1/status. Mudam só com
 * deploy da API, então ficam em cache por algumas horas.
 */
export async function obterAcervos(): Promise<Acervo[]> {
  "use cache";
  cacheLife("hours");
  const { data } = await api.GET("/v1/status");
  if (!data) throw new Error("API indisponível ao listar os acervos.");
  return data.acervos;
}
