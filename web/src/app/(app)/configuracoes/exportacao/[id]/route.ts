import { NextResponse, type NextRequest } from "next/server";
import { apiDaRequisicao } from "@/lib/api/client";

/**
 * Download da exportação (link do e-mail e botão de Configurações). O navegador não fala com a
 * API: o Next.js busca o ZIP com o token da sessão e repassa. Expirado ou de outra conta → volta
 * para Configurações, onde dá para pedir outro.
 */
export async function GET(request: NextRequest, { params }: RouteContext<"/configuracoes/exportacao/[id]">) {
  const { id } = await params;
  const api = await apiDaRequisicao();
  const { response } = await api
    .GET("/v1/eu/exportacoes/{id}/arquivo", { params: { path: { id } }, parseAs: "stream" })
    .catch(() => ({ response: undefined }));

  if (!response?.ok || !response.body) {
    return NextResponse.redirect(new URL("/configuracoes?exportacao=indisponivel#seus-dados", request.url));
  }

  return new Response(response.body, {
    headers: {
      "Content-Type": "application/zip",
      "Content-Disposition": 'attachment; filename="clio-meus-dados.zip"',
      "Cache-Control": "private, no-store",
    },
  });
}
