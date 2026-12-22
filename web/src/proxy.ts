import { NextResponse, type NextRequest } from "next/server";
import {
  COOKIE_ACESSO,
  COOKIE_RENOVACAO,
  opcoesDoCookie,
  urlDaApi,
  type TokensDeSessao,
} from "@/lib/sessao-cookies";

/** Rotas abertas a quem não tem sessão (prefixos). Todo o resto exige conta. */
const ROTAS_PUBLICAS = [
  "/entrar",
  "/cadastro",
  "/verifique-seu-email",
  "/recuperar-senha",
  "/redefinir-senha",
  "/confirmar-email",
  "/confirmar-novo-email",
  "/confirmar-exclusao",
  "/conta-excluida",
  "/termos",
  "/privacidade",
  "/offline",
];

/** Telas que não fazem sentido com sessão aberta (exatas: /entrar/link continua acessível). */
const SO_SEM_SESSAO = ["/entrar", "/cadastro"];

function ehPublica(caminho: string) {
  return ROTAS_PUBLICAS.some((rota) => caminho === rota || caminho.startsWith(`${rota}/`));
}

type Renovacao =
  | { tipo: "renovada"; tokens: TokensDeSessao }
  | { tipo: "recusada" } // refresh token inválido, expirado ou revogado
  | { tipo: "indisponivel" }; // API fora do ar: mantém o refresh token para a próxima

/**
 * Antes da renderização:
 * 1. Mantém a sessão viva: sem cookie de acesso (~15 min) mas com refresh token, troca por um
 *    novo par e repassa os cookies para a resposta e para a própria requisição.
 * 2. Redireciona de forma otimista (só olha cookies): sem sessão → /entrar?destino=…; com
 *    sessão em /entrar ou /cadastro → biblioteca. Quem decide de verdade é a API (e o DAL).
 */
export async function proxy(request: NextRequest) {
  const caminho = request.nextUrl.pathname;
  const tokenRenovacao = request.cookies.get(COOKIE_RENOVACAO)?.value;

  let renovacao: Renovacao | null = null;
  if (!request.cookies.has(COOKIE_ACESSO) && tokenRenovacao) {
    renovacao = await renovar(request, tokenRenovacao);
    if (renovacao.tipo === "renovada") {
      request.cookies.set(COOKIE_ACESSO, renovacao.tokens.tokenAcesso);
      request.cookies.set(COOKIE_RENOVACAO, renovacao.tokens.tokenRenovacao);
    } else if (renovacao.tipo === "recusada") {
      request.cookies.delete(COOKIE_RENOVACAO);
    }
  }

  const temSessao = request.cookies.has(COOKIE_ACESSO) || request.cookies.has(COOKIE_RENOVACAO);

  let resposta: NextResponse;
  if (!temSessao && !ehPublica(caminho)) {
    const entrar = new URL("/entrar", request.url);
    const destino = caminho + request.nextUrl.search;
    if (destino !== "/") entrar.searchParams.set("destino", destino);
    resposta = NextResponse.redirect(entrar);
  } else if (temSessao && SO_SEM_SESSAO.includes(caminho)) {
    resposta = NextResponse.redirect(new URL("/", request.url));
  } else {
    resposta = NextResponse.next({ request: { headers: request.headers } });
  }

  if (renovacao?.tipo === "renovada") {
    const { tokens } = renovacao;
    resposta.cookies.set(COOKIE_ACESSO, tokens.tokenAcesso, opcoesDoCookie(tokens.acessoExpiraEm));
    resposta.cookies.set(COOKIE_RENOVACAO, tokens.tokenRenovacao, opcoesDoCookie(tokens.renovacaoExpiraEm));
  } else if (renovacao?.tipo === "recusada") {
    resposta.cookies.delete(COOKIE_RENOVACAO);
  }

  return resposta;
}

async function renovar(request: NextRequest, tokenRenovacao: string): Promise<Renovacao> {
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
    if (resposta.ok) return { tipo: "renovada", tokens: (await resposta.json()) as TokensDeSessao };
    return resposta.status === 401 ? { tipo: "recusada" } : { tipo: "indisponivel" };
  } catch {
    return { tipo: "indisponivel" };
  }
}

export const config = {
  // Só páginas: ignora arquivos estáticos, otimização de imagem e ícones.
  matcher: ["/((?!_next/static|_next/image|favicon.ico|icon|apple-icon|manifest|sw\\.js|.*\\.(?:png|jpg|jpeg|svg|webp|ico|woff2?)$).*)"],
};
