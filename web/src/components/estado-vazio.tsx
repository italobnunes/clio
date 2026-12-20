import type { ReactNode } from "react";
import { Icones, type NomeIcone } from "@/components/icones";

/**
 * Estado vazio (docs/02 §5): nunca uma tela em branco. Ícone da seção num medalhão com
 * filete dourado, uma frase convidativa e, quando houver, uma ação clara.
 */
export function EstadoVazio({
  icone,
  titulo,
  children,
  acao,
}: {
  icone: NomeIcone;
  titulo: string;
  children?: ReactNode;
  acao?: ReactNode;
}) {
  const Icone = Icones[icone];
  return (
    <section className="flex flex-col items-center gap-4 rounded-lg border border-dashed border-border px-6 py-14 text-center">
      <span className="flex size-16 items-center justify-center rounded-full border border-accent/50 bg-surface text-accent-text">
        <Icone aria-hidden className="size-7" strokeWidth={1.5} />
      </span>
      <h2 className="font-literaria text-2xl text-text">{titulo}</h2>
      {children && <div className="max-w-sm text-sm text-text-secondary">{children}</div>}
      {acao && <div className="mt-2">{acao}</div>}
    </section>
  );
}
