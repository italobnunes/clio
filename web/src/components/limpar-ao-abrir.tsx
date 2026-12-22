"use client";

import { useEffect } from "react";
import { limparAparelho } from "@/lib/limpar-aparelho";

/**
 * Nas telas de entrada e de conta excluída: as páginas guardadas no aparelho eram de uma sessão
 * que acabou. A fila offline só é apagada quando a conta deixou de existir; numa sessão vencida,
 * ela é enviada depois de entrar de novo (e a API recusa o que não for da conta).
 */
export function LimparAoAbrir({ fila = false }: { fila?: boolean }) {
  useEffect(() => {
    void limparAparelho(undefined, { fila });
  }, [fila]);
  return null;
}
