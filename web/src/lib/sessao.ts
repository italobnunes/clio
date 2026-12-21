import "server-only";
import { cookies } from "next/headers";
import { redirect } from "next/navigation";
import { api, apiDaRequisicao } from "@/lib/api/client";
import type { Imagem } from "@/lib/imagens";
import { COOKIE_TEMA, COOKIE_TEMA_MAX_AGE, type Tema } from "@/lib/tema";
import { COOKIE_ACESSO, COOKIE_RENOVACAO, opcoesDoCookie, type TokensDeSessao } from "@/lib/sessao-cookies";

export type UsuarioAtual = {
  id: string;
  email: string;
  nomeExibicao: string;
  avatar: Imagem | null;
  /** Conta nova que ainda não passou pelas boas-vindas (docs/03 §2.10). */
  onboardingPendente: boolean;
};

/** Grava a sessão em cookies httpOnly. Só funciona em Server Actions e Route Handlers. */
export async function gravarSessao(tokens: TokensDeSessao) {
  const jar = await cookies();
  jar.set(COOKIE_ACESSO, tokens.tokenAcesso, opcoesDoCookie(tokens.acessoExpiraEm));
  jar.set(COOKIE_RENOVACAO, tokens.tokenRenovacao, opcoesDoCookie(tokens.renovacaoExpiraEm));

  // O tema segue a conta: ao entrar, o dispositivo passa a usar o tema salvo nela.
  const { data } = await api
    .GET("/v1/eu/preferencias", { headers: { Authorization: `Bearer ${tokens.tokenAcesso}` } })
    .catch(() => ({ data: undefined }));
  if (data) await gravarCookieTema(data.tema);
}

/** Espelha o tema num cookie legível pelo script do <head> (não é dado sensível). */
export async function gravarCookieTema(tema: Tema) {
  (await cookies()).set(COOKIE_TEMA, tema, {
    path: "/",
    sameSite: "lax",
    maxAge: COOKIE_TEMA_MAX_AGE,
    secure: process.env.NODE_ENV === "production",
  });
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

  return { id: data.id, email: data.email, nomeExibicao: data.nomeExibicao, avatar: data.avatar, onboardingPendente: data.onboardingPendente };
}

/**
 * Como usuarioAtual, mas para áreas que exigem conta: sem sessão válida, vai para /entrar.
 * O proxy já redireciona quem não tem cookie; isto cobre sessão inválida (conta removida etc.).
 */
export async function exigirUsuario(): Promise<UsuarioAtual> {
  const usuario = await usuarioAtual();
  if (!usuario) redirect("/entrar");
  return usuario;
}
