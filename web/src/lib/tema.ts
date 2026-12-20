/**
 * Tema da interface. O valor vive em `preferencias` na API (fonte da verdade, segue a
 * conta entre dispositivos) e é espelhado num cookie legível pelo script do <head>,
 * que aplica o tema antes da pintura. Sem servidor por aqui: usado no navegador também.
 */
export const TEMAS = ["escuro", "claro", "sistema"] as const;
export type Tema = (typeof TEMAS)[number];

export const TEMA_PADRAO: Tema = "escuro";
export const COOKIE_TEMA = "clio_tema";

/** Um ano: o tema é preferência do dispositivo até a próxima entrada. */
export const COOKIE_TEMA_MAX_AGE = 60 * 60 * 24 * 365;

export function ehTema(valor: unknown): valor is Tema {
  return typeof valor === "string" && (TEMAS as readonly string[]).includes(valor);
}

export function aplicarTemaNoDocumento(tema: Tema) {
  document.documentElement.setAttribute("data-tema", tema);
  document.cookie = `${COOKIE_TEMA}=${tema}; path=/; max-age=${COOKIE_TEMA_MAX_AGE}; SameSite=Lax`;
}
