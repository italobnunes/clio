import { NextResponse, type NextRequest } from "next/server";
import { obterAcervos } from "@/lib/acervos";
import { apiDaRequisicao } from "@/lib/api/client";

/**
 * Ponte da busca global: o navegador não fala com a API nem vê o token
 * (docs/10 §3.3). Devolve também os acervos, para o diálogo montar filtros e grupos
 * a partir da lista aberta.
 */
export async function GET(requisicao: NextRequest) {
  const q = requisicao.nextUrl.searchParams.get("q") ?? "";
  const tipo = requisicao.nextUrl.searchParams.get("tipo") || undefined;

  const api = await apiDaRequisicao();
  const [acervos, resposta] = await Promise.all([
    obterAcervos().catch(() => []),
    q.trim().length >= 2
      ? api.GET("/v1/busca", { params: { query: { q, tipo } }, signal: requisicao.signal }).catch(() => null)
      : null,
  ]);

  if (resposta && !resposta.data) {
    const status = resposta.response.status;
    return NextResponse.json({ erro: true }, { status: status === 401 ? 401 : status === 400 ? 400 : 502 });
  }

  const vazia = { termo: q.trim(), obras: [], externo: { situacao: "nao_configurada" as const, obras: [] } };
  return NextResponse.json(
    { acervos, busca: resposta?.data ?? vazia },
    { headers: { "Cache-Control": "private, no-store" } },
  );
}
