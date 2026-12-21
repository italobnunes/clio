"use client";

import { useId, useRef, useState } from "react";
import { Icones } from "@/components/icones";
import { Button } from "@/components/ui/button";
import { enviarImagem } from "@/lib/enviar-imagem";
import { TIPOS_IMAGEM } from "@/lib/imagens";

/**
 * Botão que escolhe uma imagem, envia direto para o armazenamento e entrega o envio pronto
 * para quem chamou confirmar (capa ou avatar). Erros e o andamento são anunciados.
 */
export function SeletorImagem({
  rotulo,
  temImagem,
  onEnviado,
  onRemover,
  rotuloRemover = "Tirar",
  dica = "JPEG, PNG ou WebP, até 5 MB.",
}: {
  /** Ex.: "capa" → "Adicionar capa" / "Trocar capa". */
  rotulo: string;
  temImagem: boolean;
  /** Recebe o envio e o arquivo (para prévia); devolve uma mensagem de erro, ou null. */
  onEnviado: (envioId: string, arquivo: File) => Promise<string | null>;
  onRemover?: () => Promise<string | null>;
  rotuloRemover?: string;
  dica?: string;
}) {
  const entrada = useRef<HTMLInputElement>(null);
  const id = useId();
  const [estado, setEstado] = useState<{ fase: "parado" | "enviando" | "removendo"; erro?: string }>({ fase: "parado" });
  const ocupado = estado.fase !== "parado";

  async function aoEscolher(arquivo: File | undefined) {
    if (!arquivo || ocupado) return;
    setEstado({ fase: "enviando" });
    const envio = await enviarImagem(arquivo);
    const erro = envio.ok ? await onEnviado(envio.envioId, arquivo) : envio.mensagem;
    setEstado({ fase: "parado", erro: erro ?? undefined });
    if (entrada.current) entrada.current.value = "";
  }

  async function remover() {
    if (!onRemover || ocupado) return;
    setEstado({ fase: "removendo" });
    const erro = await onRemover();
    setEstado({ fase: "parado", erro: erro ?? undefined });
  }

  const nome = `${temImagem ? "Trocar" : "Adicionar"} ${rotulo}`;
  return (
    <div className="flex flex-col gap-1.5">
      <div className="flex flex-wrap gap-2">
        <input
          ref={entrada}
          id={id}
          type="file"
          accept={TIPOS_IMAGEM.join(",")}
          className="sr-only"
          tabIndex={-1}
          aria-hidden
          onChange={(e) => aoEscolher(e.target.files?.[0])}
        />
        <Button
          type="button"
          variant="outline"
          size="sm"
          aria-busy={estado.fase === "enviando"}
          aria-describedby={`${id}-dica`}
          onClick={() => !ocupado && entrada.current?.click()}
        >
          <Icones.imagem aria-hidden />
          {estado.fase === "enviando" ? "Enviando…" : nome}
        </Button>
        {temImagem && onRemover && (
          <Button type="button" variant="ghost" size="sm" aria-busy={estado.fase === "removendo"} onClick={remover}>
            {estado.fase === "removendo" ? "Tirando…" : rotuloRemover}
          </Button>
        )}
      </div>
      <p id={`${id}-dica`} className="text-xs text-text-tertiary">
        {dica}
      </p>
      <p role="status" aria-live="polite" className="text-xs text-danger empty:hidden">
        {estado.erro}
      </p>
    </div>
  );
}
