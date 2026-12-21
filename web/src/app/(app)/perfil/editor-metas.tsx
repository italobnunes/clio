"use client";

import { useRouter } from "next/navigation";
import { useId, useState, useTransition } from "react";
import { Button } from "@/components/ui/button";
import { CLASSE_ENTRADA } from "@/components/formulario";
import type { TipoObra } from "@/lib/obras";
import { cn } from "@/lib/utils";
import { salvarMeta } from "./acoes-metas";

type MetaAcervo = { tipo: TipoObra; nome: string; meta: number | null };

/** Metas do ano por acervo (D15): cada uma opcional, de 1 a 1000 ciclos concluídos. */
/** `sempreAberto`: sem o botão de abrir e fechar (nas boas-vindas, onde a meta é o próprio passo). */
export function EditorMetas({
  ano,
  acervos,
  editavel,
  sempreAberto = false,
}: {
  ano: number;
  acervos: MetaAcervo[];
  editavel: boolean;
  sempreAberto?: boolean;
}) {
  const [aberto, setAberto] = useState(sempreAberto);
  const idPainel = useId();
  if (!editavel) return null;

  return (
    <div className={cn("flex flex-col gap-3", !sempreAberto && "border-t border-border pt-4")}>
      {!sempreAberto && (
        <Button
          type="button"
          variant="ghost"
          size="sm"
          className="self-start"
          aria-expanded={aberto}
          aria-controls={idPainel}
          onClick={() => setAberto((a) => !a)}
        >
          {acervos.some((a) => a.meta !== null) ? `Metas de ${ano}` : `Definir metas de ${ano}`}
        </Button>
      )}
      <div id={idPainel} hidden={!aberto} className="flex flex-col gap-3">
        <p className="text-sm text-text-secondary">
          Quantas obras concluir em {ano}, por acervo. Releituras contam. Deixe em branco para não ter meta.
        </p>
        <ul className="grid gap-3 sm:grid-cols-3">
          {acervos.map((a) => (
            <LinhaMeta key={a.tipo} ano={ano} acervo={a} />
          ))}
        </ul>
      </div>
    </div>
  );
}

function LinhaMeta({ ano, acervo }: { ano: number; acervo: MetaAcervo }) {
  const router = useRouter();
  const id = useId();
  const [valor, setValor] = useState(acervo.meta === null ? "" : String(acervo.meta));
  const [mensagem, setMensagem] = useState<{ erro: boolean; texto: string } | null>(null);
  const [pendente, iniciar] = useTransition();
  const alterado = valor.trim() !== (acervo.meta === null ? "" : String(acervo.meta));

  function salvar(evento: React.FormEvent) {
    evento.preventDefault();
    const texto = valor.trim();
    const alvo = texto === "" ? null : Number(texto);
    if (alvo !== null && (!Number.isInteger(alvo) || alvo < 1 || alvo > 1000)) {
      setMensagem({ erro: true, texto: "Use um número de 1 a 1000." });
      return;
    }
    iniciar(async () => {
      const resultado = await salvarMeta(ano, acervo.tipo, alvo);
      if (!resultado.ok) {
        setMensagem({ erro: true, texto: resultado.mensagem });
        return;
      }
      setMensagem({ erro: false, texto: alvo === null ? "Meta removida." : "Meta salva." });
      router.refresh();
    });
  }

  return (
    <li>
      <form onSubmit={salvar} className="flex flex-col gap-1.5">
        <label htmlFor={id} className="text-sm text-text">
          {acervo.nome}
        </label>
        <div className="flex gap-2">
          <input
            id={id}
            type="number"
            inputMode="numeric"
            min={1}
            max={1000}
            step={1}
            placeholder="Sem meta"
            value={valor}
            onChange={(e) => {
              setValor(e.target.value);
              setMensagem(null);
            }}
            aria-describedby={mensagem ? `${id}-msg` : undefined}
            aria-invalid={mensagem?.erro || undefined}
            className={cn(CLASSE_ENTRADA, "w-28 tabular-nums")}
          />
          <Button type="submit" variant="outline" disabled={pendente || !alterado}>
            {pendente ? "Salvando…" : "Salvar"}
          </Button>
        </div>
        {mensagem && (
          <p id={`${id}-msg`} role={mensagem.erro ? "alert" : "status"} className={cn("text-xs", mensagem.erro ? "text-danger" : "text-text-secondary")}>
            {mensagem.texto}
          </p>
        )}
      </form>
    </li>
  );
}
