"use client";

import { useRouter } from "next/navigation";
import { SeletorImagem } from "@/components/seletor-imagem";
import { definirAvatar } from "../_imagens/acoes";

export function EditorAvatar({ temAvatar }: { temAvatar: boolean }) {
  const router = useRouter();

  async function confirmar(envioId: string | null) {
    const resultado = await definirAvatar(envioId);
    if (!resultado.ok) return resultado.mensagem;
    router.refresh();
    return null;
  }

  return (
    <SeletorImagem
      rotulo="foto"
      temImagem={temAvatar}
      onEnviado={(envioId) => confirmar(envioId)}
      onRemover={() => confirmar(null)}
      rotuloRemover="Tirar foto"
      dica="JPEG, PNG ou WebP, até 5 MB. A foto é recortada em quadrado, pelo centro."
    />
  );
}
