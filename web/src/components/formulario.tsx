"use client";

import { useFormStatus } from "react-dom";
import type { ReactNode } from "react";

/** Estado devolvido pelas Server Actions dos formulários de conta. */
export type EstadoFormulario = {
  mensagem?: string;
  tipo?: "erro" | "sucesso";
  campos?: Record<string, string[]>;
  valores?: Record<string, string>;
};

export const estadoInicial: EstadoFormulario = {};

/** Visual comum de campos de texto, número e seleção. */
export const CLASSE_ENTRADA =
  "rounded-md border border-border bg-bg px-3 py-2.5 text-text outline-none transition-colors placeholder:text-text-tertiary focus-visible:border-accent focus-visible:ring-2 focus-visible:ring-accent/40 aria-invalid:border-danger";

export function Campo({
  nome,
  rotulo,
  tipo = "text",
  estado,
  autoComplete,
  dica,
  required = true,
}: {
  nome: string;
  rotulo: string;
  tipo?: "text" | "email" | "password";
  estado: EstadoFormulario;
  autoComplete?: string;
  dica?: string;
  required?: boolean;
}) {
  const erros = estado.campos?.[nome];
  const idErro = `${nome}-erro`;
  const idDica = `${nome}-dica`;
  const descritoPor = [erros ? idErro : null, dica ? idDica : null].filter(Boolean).join(" ") || undefined;

  return (
    <div className="flex flex-col gap-1.5">
      <label htmlFor={nome} className="text-sm font-medium text-text">
        {rotulo}
      </label>
      <input
        id={nome}
        name={nome}
        type={tipo}
        required={required}
        autoComplete={autoComplete}
        defaultValue={tipo === "password" ? undefined : estado.valores?.[nome]}
        aria-invalid={erros ? true : undefined}
        aria-describedby={descritoPor}
        className={CLASSE_ENTRADA}
      />
      {dica && (
        <p id={idDica} className="text-xs text-text-secondary">
          {dica}
        </p>
      )}
      {erros && (
        <p id={idErro} className="text-sm text-danger">
          {erros.join(" ")}
        </p>
      )}
    </div>
  );
}

export function Caixa({ nome, estado, children }: { nome: string; estado: EstadoFormulario; children: ReactNode }) {
  const erros = estado.campos?.[nome];
  return (
    <div className="flex flex-col gap-1">
      <label className="flex items-start gap-3 text-sm text-text-secondary">
        <input
          type="checkbox"
          name={nome}
          required
          defaultChecked={estado.valores?.[nome] === "on"}
          aria-invalid={erros ? true : undefined}
          aria-describedby={erros ? `${nome}-erro` : undefined}
          className="mt-0.5 size-4 shrink-0 accent-[var(--accent)]"
        />
        <span>{children}</span>
      </label>
      {erros && (
        <p id={`${nome}-erro`} className="pl-7 text-sm text-danger">
          {erros.join(" ")}
        </p>
      )}
    </div>
  );
}

export function BotaoEnviar({ children, pendente }: { children: ReactNode; pendente: string }) {
  const { pending } = useFormStatus();
  return (
    <button
      type="submit"
      disabled={pending}
      aria-disabled={pending}
      className="rounded-md bg-accent px-4 py-2.5 font-medium text-on-accent transition-colors hover:bg-accent-hover focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent disabled:cursor-wait disabled:opacity-70"
    >
      {pending ? pendente : children}
    </button>
  );
}

export function Aviso({ estado }: { estado: EstadoFormulario }) {
  if (!estado.mensagem) return null;
  const erro = estado.tipo !== "sucesso";
  return (
    <p
      role={erro ? "alert" : "status"}
      className={`rounded-md border px-3 py-2.5 text-sm ${
        erro ? "border-danger/50 text-danger" : "border-success/50 text-success"
      }`}
    >
      {estado.mensagem}
    </p>
  );
}
