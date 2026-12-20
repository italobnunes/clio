/**
 * Nomes e opções dos cookies de sessão. Sem dependências de servidor, para ser usado
 * tanto pelo proxy quanto por Server Actions. Ver docs/10-stack-e-arquitetura.md §3.3.
 */
export const COOKIE_ACESSO = "clio_at";
export const COOKIE_RENOVACAO = "clio_rt";

export type TokensDeSessao = {
  tokenAcesso: string;
  acessoExpiraEm: string;
  tokenRenovacao: string;
  renovacaoExpiraEm: string;
};

export function opcoesDoCookie(expiraEm: string) {
  return {
    httpOnly: true,
    secure: process.env.NODE_ENV === "production",
    sameSite: "lax" as const,
    path: "/",
    expires: new Date(expiraEm),
  };
}

export function urlDaApi(): string {
  return process.env.CLIO_API_URL ?? "http://localhost:5080";
}
