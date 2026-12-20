import "server-only";
import createClient from "openapi-fetch";
import { cookies, headers } from "next/headers";
import { COOKIE_ACESSO, urlDaApi } from "@/lib/sessao-cookies";
import type { paths } from "./schema";

/**
 * Cliente tipado da API do Clio, gerado a partir do OpenAPI (`pnpm api:gen`).
 * Uso exclusivo no servidor do Next.js: o navegador nunca fala direto com a API
 * nem vê os tokens (ver docs/10-stack-e-arquitetura.md §3.3).
 */
export const api = createClient<paths>({ baseUrl: urlDaApi() });

/**
 * Cliente que repassa à API o IP e o navegador do visitante (limite de tentativas e
 * registro de sessões) e, se houver sessão, o token de acesso.
 */
export async function apiDaRequisicao() {
  const entrada = await headers();
  const cabecalhos: Record<string, string> = {};

  const ip = entrada.get("x-forwarded-for") ?? entrada.get("x-real-ip");
  if (ip) cabecalhos["X-Forwarded-For"] = ip;

  const navegador = entrada.get("user-agent");
  if (navegador) cabecalhos["User-Agent"] = navegador;

  const tokenAcesso = (await cookies()).get(COOKIE_ACESSO)?.value;
  if (tokenAcesso) cabecalhos.Authorization = `Bearer ${tokenAcesso}`;

  return createClient<paths>({ baseUrl: urlDaApi(), headers: cabecalhos });
}

/** Formato dos erros da API (ProblemDetails, com `codigo` e `errors` opcionais). */
export type ProblemaDaApi = {
  title?: string | null;
  codigo?: string;
  errors?: Record<string, string[]>;
};
