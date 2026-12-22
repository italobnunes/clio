"use client";

import { esvaziarFila } from "@/lib/fila-offline";

/**
 * Ao sair da conta (ou excluí-la), o aparelho esquece o que era dela: as páginas guardadas pelo
 * service worker e a fila offline. O que estava na fila é enviado antes, se houver rede.
 */
export async function limparAparelho(enviarAntes?: () => Promise<unknown>, { fila = true } = {}) {
  if (enviarAntes && navigator.onLine) await enviarAntes().catch(() => undefined);
  if (fila) await esvaziarFila().catch(() => undefined);
  navigator.serviceWorker?.controller?.postMessage({ tipo: "limpar-dados" });
  if ("caches" in window) {
    const nomes = await caches.keys();
    await Promise.all(nomes.filter((n) => n.startsWith("clio-paginas-")).map((n) => caches.delete(n)));
  }
}
