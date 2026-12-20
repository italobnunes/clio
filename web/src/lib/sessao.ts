import "server-only";
import { cookies } from "next/headers";
import { apiDaRequisicao } from "@/lib/api/client";
import { COOKIE_ACESSO, COOKIE_RENOVACAO, opcoesDoCookie, type TokensDeSessao } from "@/lib/sessao-cookies";

export type UsuarioAtual = {
  id: string;
  email: string;
  nomeExibicao: string;
};

/** Grava a sessão em cookies httpOnly. Só funciona em Server Actions e Route Handlers. */
export async function gravarSessao(tokens: TokensDeSessao) {
  const jar = await cookies();
  jar.set(COOKIE_ACESSO, tokens.tokenAcesso, opcoesDoCookie(tokens.acessoExpiraEm));
  jar.set(COOKIE_RENOVACAO, tokens.tokenRenovacao, opcoesDoCookie(tokens.renovacaoExpiraEm));
}

export async function limparSessao() {
  const jar = await cookies();
  jar.delete(COOKIE_ACESSO);
  jar.delete(COOKIE_RENOVACAO);
}

export async function tokenDeRenovacao(): Promise<string | undefined> {
  return (await cookies()).get(COOKIE_RENOVACAO)?.value;
}

/**
 * Usuário da sessão atual, ou null. Lê cookies (dado de requisição): quem chama
 * precisa estar dentro de um <Suspense>. O proxy já renovou o token se necessário.
 */
export async function usuarioAtual(): Promise<UsuarioAtual | null> {
  if (!(await cookies()).has(COOKIE_ACESSO)) return null;

  const cliente = await apiDaRequisicao();
  const { data } = await cliente.GET("/v1/eu").catch(() => ({ data: undefined }));
  if (!data) return null;

  return { id: data.id, email: data.email, nomeExibicao: data.nomeExibicao };
}
