import "server-only";
import createClient from "openapi-fetch";
import type { paths } from "./schema";

/**
 * Cliente tipado da API do Clio, gerado a partir do OpenAPI (`pnpm api:gen`).
 * Uso exclusivo no servidor do Next.js: o navegador nunca fala direto com a API
 * (ver docs/10-stack-e-arquitetura.md §3.3).
 */
export const api = createClient<paths>({
  baseUrl: process.env.CLIO_API_URL ?? "http://localhost:5080",
});
