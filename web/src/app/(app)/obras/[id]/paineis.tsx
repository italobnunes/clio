"use client";

import { useId, useState, type ReactNode } from "react";
import { CLASSE_ENTRADA } from "@/components/formulario";
import { Button } from "@/components/ui/button";
import { hojeIso, type DataAproximada, type PrecisaoData } from "@/lib/biblioteca";


export function Acoes({
  pendente,
  rotulo,
  onCancelar,
  destrutiva,
  rotuloCancelar = "Cancelar",
}: {
  pendente: boolean;
  rotulo: string;
  onCancelar: () => void;
  destrutiva?: boolean;
  rotuloCancelar?: string;
}) {
  return (
    <div className="flex flex-wrap gap-2">
      <Button type="submit" variant={destrutiva ? "destructive" : "default"} disabled={pendente}>
        {pendente ? "Salvando…" : rotulo}
      </Button>
      <Button type="button" variant="ghost" disabled={pendente} onClick={onCancelar}>
        {rotuloCancelar}
      </Button>
    </div>
  );
}

export function Formulario({ children, onEnviar, onCancelar }: { children: ReactNode; onEnviar: () => void; onCancelar: () => void }) {
  return (
    <form
      className="flex flex-col gap-3"
      onSubmit={(e) => {
        e.preventDefault();
        onEnviar();
      }}
      onKeyDown={(e) => {
        if (e.key === "Escape") onCancelar();
      }}
    >
      {children}
    </form>
  );
}

const ROTULO_PRECISAO: Record<PrecisaoData, string> = { dia: "No dia", mes: "No mês", ano: "No ano" };

/** Data de término com a precisão que a pessoa lembra (docs/04 §1.3). */
export function PainelConcluir({
  titulo,
  inicio,
  inicial,
  rotulo = "Concluir",
  rotuloCancelar,
  pendente,
  onConfirmar,
  onCancelar,
}: {
  titulo: string;
  inicio?: DataAproximada | null;
  /** Data já escolhida (ao corrigir o término). */
  inicial?: DataAproximada | null;
  rotulo?: string;
  rotuloCancelar?: string;
  pendente: boolean;
  onConfirmar: (data: DataAproximada) => void;
  onCancelar: () => void;
}) {
  const hoje = hojeIso();
  const base = inicial?.valor ?? hoje;
  const [precisao, setPrecisao] = useState<PrecisaoData>(inicial?.precisao ?? "dia");
  const [dia, setDia] = useState(base);
  const [mes, setMes] = useState(base.slice(0, 7));
  const [ano, setAno] = useState(base.slice(0, 4));
  const id = useId();

  const valor = precisao === "dia" ? dia : precisao === "mes" ? `${mes}-01` : `${ano}-01-01`;
  const valido = /^\d{4}-\d{2}-\d{2}$/.test(valor) && valor >= "1900-01-01";

  return (
    <Formulario onEnviar={() => valido && onConfirmar({ valor, precisao })} onCancelar={onCancelar}>
      <fieldset className="flex flex-col gap-3">
        <legend className="mb-2 text-sm font-medium text-text">{titulo}</legend>
        <div className="flex flex-wrap gap-2" role="radiogroup" aria-label="Precisão da data">
          {(Object.keys(ROTULO_PRECISAO) as PrecisaoData[]).map((p) => (
            <label
              key={p}
              className="cursor-pointer rounded-full border border-border px-3 py-1 text-sm text-text-secondary has-checked:border-accent has-checked:text-accent-text has-focus-visible:ring-2 has-focus-visible:ring-accent/60"
            >
              <input
                type="radio"
                name={`${id}-precisao`}
                value={p}
                checked={precisao === p}
                onChange={() => setPrecisao(p)}
                className="sr-only"
              />
              {ROTULO_PRECISAO[p]}
            </label>
          ))}
        </div>
        <label htmlFor={`${id}-data`} className="sr-only">
          {precisao === "dia" ? "Dia" : precisao === "mes" ? "Mês" : "Ano"}
        </label>
        {precisao === "dia" ? (
          <input id={`${id}-data`} type="date" required autoFocus value={dia} max={hoje} min={inicio?.valor ?? "1900-01-01"}
            onChange={(e) => setDia(e.target.value)} className={`${CLASSE_ENTRADA} w-fit`} />
        ) : precisao === "mes" ? (
          <input id={`${id}-data`} type="month" required value={mes} max={hoje.slice(0, 7)} min="1900-01"
            onChange={(e) => setMes(e.target.value)} placeholder="AAAA-MM" className={`${CLASSE_ENTRADA} w-fit`} />
        ) : (
          <input id={`${id}-data`} type="number" required inputMode="numeric" value={ano} min={1900} max={Number(hoje.slice(0, 4))}
            onChange={(e) => setAno(e.target.value)} className={`${CLASSE_ENTRADA} w-28`} />
        )}
      </fieldset>
      <Acoes pendente={pendente} rotulo={rotulo} rotuloCancelar={rotuloCancelar} onCancelar={onCancelar} />
    </Formulario>
  );
}

export function PainelAbandonar({ pendente, onConfirmar, onCancelar }: { pendente: boolean; onConfirmar: (motivo: string | null) => void; onCancelar: () => void }) {
  const [motivo, setMotivo] = useState("");
  const id = useId();
  return (
    <Formulario onEnviar={() => onConfirmar(motivo.trim() || null)} onCancelar={onCancelar}>
      <label htmlFor={id} className="text-sm font-medium text-text">
        Por que parou? <span className="font-normal text-text-secondary">(opcional)</span>
      </label>
      <textarea id={id} autoFocus value={motivo} maxLength={500} rows={3} onChange={(e) => setMotivo(e.target.value)}
        className={CLASSE_ENTRADA} />
      <p className="text-xs text-text-secondary">O progresso fica guardado. Dá para retomar depois.</p>
      <Acoes pendente={pendente} rotulo="Abandonar" onCancelar={onCancelar} />
    </Formulario>
  );
}

export function PainelConfirmacao({ texto, rotulo, pendente, onConfirmar, onCancelar }: { texto: string; rotulo: string; pendente: boolean; onConfirmar: () => void; onCancelar: () => void }) {
  return (
    <Formulario onEnviar={onConfirmar} onCancelar={onCancelar}>
      <p className="text-sm text-text">{texto}</p>
      <ConfirmacaoComFoco>
        <Acoes pendente={pendente} rotulo={rotulo} onCancelar={onCancelar} destrutiva />
      </ConfirmacaoComFoco>
    </Formulario>
  );
}

/** Põe o foco no "Cancelar" ao abrir uma confirmação destrutiva: Enter por engano não apaga. */
function ConfirmacaoComFoco({ children }: { children: ReactNode }) {
  return (
    <div
      ref={(el) => {
        el?.querySelector<HTMLButtonElement>("button[type=button]")?.focus();
      }}
    >
      {children}
    </div>
  );
}
