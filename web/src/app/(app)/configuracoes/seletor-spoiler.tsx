"use client";

import { useState, useTransition } from "react";
import { ROTULO_MODO_SPOILER, type ModoSpoiler } from "@/lib/anotacoes";
import { cn } from "@/lib/utils";
import { salvarModoSpoiler } from "./acoes";

const MODOS = Object.keys(ROTULO_MODO_SPOILER) as ModoSpoiler[];

/** Modo global de spoiler (docs/04 §3): uma configuração única, com três valores. */
export function SeletorSpoiler({ modoAtual }: { modoAtual: ModoSpoiler }) {
  const [modo, setModo] = useState(modoAtual);
  const [erro, setErro] = useState<string | null>(null);
  const [, iniciar] = useTransition();

  function escolher(novo: ModoSpoiler) {
    const anterior = modo;
    setModo(novo);
    setErro(null);
    iniciar(async () => {
      const resultado = await salvarModoSpoiler(novo);
      if (!resultado.ok) {
        setModo(anterior);
        setErro(resultado.mensagem);
      }
    });
  }

  return (
    <fieldset className="flex flex-col gap-3">
      <legend className="mb-3 text-sm font-medium text-text">Spoilers</legend>
      <div className="grid gap-3 sm:grid-cols-3">
        {MODOS.map((valor) => (
          <label
            key={valor}
            className={cn(
              "flex cursor-pointer flex-col gap-1 rounded-md border p-4 transition-colors has-[:focus-visible]:ring-2 has-[:focus-visible]:ring-accent/60",
              modo === valor ? "border-accent bg-surface-raised" : "border-border hover:bg-surface-raised/60",
            )}
          >
            <input
              type="radio"
              name="modo-spoiler"
              value={valor}
              checked={modo === valor}
              onChange={() => escolher(valor)}
              className="sr-only"
            />
            <span className="text-sm font-medium text-text">{ROTULO_MODO_SPOILER[valor].titulo}</span>
            <span className="text-xs text-text-secondary">{ROTULO_MODO_SPOILER[valor].descricao}</span>
          </label>
        ))}
      </div>
      <p className="text-xs text-text-secondary">
        Vale para as anotações e, quando chegarem, para resenhas e o fórum. Algo selado sempre abre com um toque.
      </p>
      {erro && (
        <p role="alert" className="text-sm text-danger">
          {erro}
        </p>
      )}
    </fieldset>
  );
}
