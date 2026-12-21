"use client";

import { useId, useState, type PointerEvent } from "react";
import { Icones } from "@/components/icones";
import { cn } from "@/lib/utils";

/** "4,5" — a nota como se lê em português. */
export function formatarNota(nota: number) {
  return nota.toLocaleString("pt-BR", { maximumFractionDigits: 1 });
}

export function descreverNota(nota: number | null) {
  if (nota === null) return "Sem nota";
  return `${formatarNota(nota)} ${nota === 1 ? "estrela" : "estrelas"}`;
}

/** Uma estrela cheia, meia ou vazia: o contorno embaixo e o preenchimento recortado por cima. */
function Estrela({ preenchida, className }: { preenchida: number; className?: string }) {
  return (
    <span className={cn("relative inline-flex shrink-0", className)}>
      <Icones.estrela aria-hidden className="size-full text-text-tertiary" strokeWidth={1.5} />
      {preenchida > 0 && (
        <span className="absolute inset-y-0 left-0 overflow-hidden" style={{ width: `${preenchida * 100}%` }}>
          <Icones.estrela aria-hidden className="h-full w-auto aspect-square fill-accent text-accent" strokeWidth={1.5} />
        </span>
      )}
    </span>
  );
}

function preenchimento(nota: number, i: number) {
  return nota >= i ? 1 : nota >= i - 0.5 ? 0.5 : 0;
}

/** Estrelas só para ler (cartão, registro). */
export function Estrelas({ nota, className, tamanho = "size-4" }: { nota: number; className?: string; tamanho?: string }) {
  return (
    <span role="img" aria-label={descreverNota(nota)} className={cn("inline-flex items-center gap-0.5", className)}>
      {[1, 2, 3, 4, 5].map((i) => (
        <Estrela key={i} preenchida={preenchimento(nota, i)} className={tamanho} />
      ))}
    </span>
  );
}

/**
 * Escolha da nota de 0,5 a 5 (docs/04 §5). O controle acessível é um range (setas mudam meia
 * estrela, Home tira a nota); as estrelas desenhadas aceitam toque e clique, na metade esquerda
 * ou direita de cada uma.
 */
export function SeletorEstrelas({
  valor,
  onChange,
  rotulo,
  disabled,
}: {
  valor: number | null;
  onChange: (nota: number | null) => void;
  rotulo: string;
  disabled?: boolean;
}) {
  const id = useId();
  const [previa, setPrevia] = useState<number | null>(null);
  const mostrada = previa ?? valor ?? 0;

  function notaNoPonto(e: PointerEvent<HTMLDivElement>) {
    const caixa = e.currentTarget.getBoundingClientRect();
    const fracao = Math.min(Math.max((e.clientX - caixa.left) / caixa.width, 0), 1);
    return Math.max(0.5, Math.ceil(fracao * 10) / 2);
  }

  return (
    <div className="flex flex-col gap-2">
      <label htmlFor={id} className="text-sm text-text">
        {rotulo}
      </label>
      <div className="flex flex-wrap items-center gap-3">
        <div className="relative rounded-md has-[:focus-visible]:ring-2 has-[:focus-visible]:ring-accent/60">
          <input
            id={id}
            type="range"
            min={0}
            max={5}
            step={0.5}
            value={valor ?? 0}
            disabled={disabled}
            aria-valuetext={descreverNota(valor)}
            onChange={(e) => {
              const n = Number(e.target.value);
              onChange(n === 0 ? null : n);
            }}
            className="peer sr-only"
          />
          <div
            aria-hidden
            className={cn("flex cursor-pointer touch-none gap-1 p-1", disabled && "pointer-events-none opacity-60")}
            onPointerMove={(e) => e.pointerType === "mouse" && setPrevia(notaNoPonto(e))}
            onPointerLeave={() => setPrevia(null)}
            onPointerDown={(e) => {
              e.preventDefault();
              const nota = notaNoPonto(e);
              onChange(nota === valor ? null : nota); // tocar na mesma nota tira
              document.getElementById(id)?.focus({ preventScroll: true });
            }}
          >
            {[1, 2, 3, 4, 5].map((i) => (
              <Estrela key={i} preenchida={preenchimento(mostrada, i)} className="size-9" />
            ))}
          </div>
        </div>
        <span className="min-w-24 text-sm text-text-secondary tabular-nums" aria-hidden>
          {descreverNota(previa ?? valor)}
        </span>
      </div>
    </div>
  );
}
