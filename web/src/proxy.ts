import { NextResponse, type NextRequest } from "next/server";
import {
  COOKIE_ACESSO,
  COOKIE_RENOVACAO,
  opcoesDoCookie,
  urlDaApi,
  type TokensDeSessao,
} from "@/lib/sessao-cookies";

/**
 * Renova a sessão antes da renderização: o cookie de acesso expira junto com o JWT
 * (~15 min); se ele sumiu e ainda há refresh token, troca por um novo par e repassa
 * os cookies tanto para a resposta quanto para a própria requisição em renderização.
 * A autorização de verdade acontece na API; o proxy só mantém a sessão viva.
 */
export async function proxy(request: NextRequest) {
  const temAcesso = request.cookies.has(COOKIE_ACESSO);
  const renovacao = request.cookies.get(COOKIE_RENOVACAO)?.value;

  if (temAcesso || !renovacao) {
    return NextResponse.next();
  }

  const tokens = await renovar(request, renovacao);

  if (!tokens) {
    request.cookies.delete(COOKIE_RENOVACAO);
    const resposta = NextResponse.next({ request: { headers: request.headers } });
    resposta.cookies.delete(COOKIE_RENOVACAO);
    return resposta;
  }

  request.cookies.set(COOKIE_ACESSO, tokens.tokenAcesso);
  request.cookies.set(COOKIE_RENOVACAO, tokens.tokenRenovacao);
  const resposta = NextResponse.next({ request: { headers: request.headers } });
  resposta.cookies.set(COOKIE_ACESSO, tokens.tokenAcesso, opcoesDoCookie(tokens.acessoExpiraEm));
  resposta.cookies.set(COOKIE_RENOVACAO, tokens.tokenRenovacao, opcoesDoCookie(tokens.renovacaoExpiraEm));
  return resposta;
}

async function renovar(request: NextRequest, tokenRenovacao: string): Promise<TokensDeSessao | null> {
  const cabecalhos: Record<string, string> = { "Content-Type": "application/json" };
  const ip = request.headers.get("x-forwarded-for");
  if (ip) cabecalhos["X-Forwarded-For"] = ip;
  const navegador = request.headers.get("user-agent");
  if (navegador) cabecalhos["User-Agent"] = navegador;

  try {
    const resposta = await fetch(`${urlDaApi()}/v1/auth/renovar`, {
      method: "POST",
      headers: cabecalhos,
      body: JSON.stringify({ tokenRenovacao }),
      cache: "no-store",
    });
    return resposta.ok ? ((await resposta.json()) as TokensDeSessao) : null;
  } catch {
    return null; // API fora do ar: segue sem sessão nesta requisição, sem apagar o refresh token
  }
}

export const config = {
  // Só páginas: ignora arquivos estáticos, otimização de imagem e ícones.
  matcher: ["/((?!_next/static|_next/image|favicon.ico|icon|apple-icon|manifest|.*\\.(?:png|jpg|jpeg|svg|webp|ico|woff2?)$).*)"],
};
