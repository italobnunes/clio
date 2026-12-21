"use client";

import { useRouter } from "next/navigation";
import { SeletorImagem } from "@/components/seletor-imagem";
import { definirCapa } from "../../_imagens/acoes";

/** Trocar ou tirar a capa: só quem cadastrou, enquanto a obra aguarda validação. */
export function EditorCapa({ obraId, temCapa }: { obraId: string; temCapa: boolean }) {
  const router = useRouter();

  async function confirmar(envioId: string | null) {
    const resultado = await definirCapa(obraId, envioId);
    if (!resultado.ok) return resultado.mensagem;
    router.refresh();
    return null;
  }

  return (
    <SeletorImagem
      rotulo="capa"
      temImagem={temCapa}
      onEnviado={(envioId) => confirmar(envioId)}
      onRemover={() => confirmar(null)}
      rotuloRemover="Tirar capa"
      dica="JPEG, PNG ou WebP, até 5 MB. A capa é recortada em 2:3, pelo centro."
    />
  );
}
