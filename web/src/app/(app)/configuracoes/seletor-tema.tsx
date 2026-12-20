"use client";

import { useState, useTransition } from "react";
import { aplicarTemaNoDocumento, type Tema } from "@/lib/tema";
import { cn } from "@/lib/utils";
import { salvarTema } from "./acoes";

const OPCOES: { valor: Tema; rotulo: string; descricao: string }[] = [
  { valor: "escuro", rotulo: "Escuro", descricao: "Azul da meia-noite, o padrão do Clio" },
  { valor: "claro", rotulo: "Claro", descricao: "Papiro, para leitura confortável" },
  { valor: "sistema", rotulo: "Sistema", descricao: "Segue o modo do seu dispositivo" },
];

/** O tema muda na hora; a gravação na conta acontece em seguida e, se falhar, volta atrás. */
export function SeletorTema({ temaAtual }: { temaAtual: Tema }) {
  const [tema, setTema] = useState(temaAtual);
  const [erro, setErro] = useState<string | null>(null);
  const [, iniciar] = useTransition();

  function escolher(novo: Tema) {
    const anterior = tema;
    setTema(novo);
    setErro(null);
    aplicarTemaNoDocumento(novo);
    iniciar(async () => {
      const resultado = await salvarTema(novo);
      if (!resultado.ok) {
        setTema(anterior);
        aplicarTemaNoDocumento(anterior);
        setErro(resultado.mensagem);
      }
    });
  }

  return (
    <fieldset className="flex flex-col gap-3">
      <legend className="mb-3 text-sm font-medium text-text">Tema</legend>
      <div className="grid gap-3 sm:grid-cols-3">
        {OPCOES.map((opcao) => (
          <label
            key={opcao.valor}
            className={cn(
              "flex cursor-pointer flex-col gap-1 rounded-md border p-4 transition-colors has-[:focus-visible]:ring-2 has-[:focus-visible]:ring-accent/60",
              tema === opcao.valor ? "border-accent bg-surface-raised" : "border-border hover:bg-surface-raised/60",
            )}
          >
            <input
              type="radio"
              name="tema"
              value={opcao.valor}
              checked={tema === opcao.valor}
              onChange={() => escolher(opcao.valor)}
              className="sr-only"
            />
            <span className="text-sm font-medium text-text">{opcao.rotulo}</span>
            <span className="text-xs text-text-secondary">{opcao.descricao}</span>
          </label>
        ))}
      </div>
      {erro && (
        <p role="alert" className="text-sm text-danger">
          {erro}
        </p>
      )}
    </fieldset>
  );
}
