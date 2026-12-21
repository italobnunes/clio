"use client";

import { useId, useState } from "react";
import { CLASSE_ENTRADA } from "@/components/formulario";
import { Button } from "@/components/ui/button";
import {
  ROTULO_MODO,
  descreverProgresso,
  episodioAbsoluto,
  fimDaTemporada,
  formatarData,
  formatarEpisodio,
  formatarMinutos,
  fracao,
  lerMinutos,
  numero,
  type ModoProgresso,
  type Progresso,
  type Registro,
  type TemporadaSimples,
} from "@/lib/biblioteca";
import type { SituacaoPublicacao, TipoObra } from "@/lib/obras";

export type AcoesProgresso = {
  pendente: boolean;
  /** Nova posição absoluta, com a frase para o leitor de tela. */
  onAtualizar: (valor: number, modo: ModoProgresso | null, totalPaginas: number | null, aviso: string) => void;
  /** Concluir hoje, num toque ("Assisti", "Ficar em dia"). */
  onConcluirHoje: () => void;
  /** Abrir o painel de conclusão com data. Sem ele (progresso rápido), conclui hoje. */
  onAbrirConcluir?: () => void;
};

/**
 * Progresso do ciclo atual por acervo (docs/04 §2): páginas, % ou minutos para livro;
 * "+1 episódio" e "temporada inteira" para série; "Assisti" e minuto para filme.
 */
export function PainelProgresso({
  registro,
  tipo,
  temporadas,
  situacao,
  acoes,
}: {
  // O registro completo (página da obra) ou um item da biblioteca: só estes campos importam.
  registro: Pick<Registro, "status" | "progresso" | "atualizadoEm">;
  tipo: TipoObra;
  temporadas: TemporadaSimples[];
  situacao: SituacaoPublicacao | null;
  acoes: AcoesProgresso;
}) {
  const p = registro.progresso;
  const concluido = registro.status === "concluido";
  if (concluido && !p.emDia) return null;
  if (!concluido && !p.podeAtualizar && tipo !== "filme") return null;

  const emAndamento = tipo === "serie" && (situacao === "em_andamento" || situacao === "hiato");

  return (
    <div className="flex flex-col gap-3 border-t border-border pt-4">
      {p.emDia && (
        <p className="flex flex-wrap items-center gap-2 text-sm text-text-secondary">
          <span className="rounded-full bg-accent/15 px-2.5 py-0.5 text-accent-text">Em dia</span>
          {p.emDiaDesde && `desde ${formatarData({ valor: p.emDiaDesde, precisao: "dia" })}`}
        </p>
      )}

      {(!concluido || p.novidadeDisponivel) && <BarraProgresso progresso={p} />}

      {p.novidadeDisponivel && p.proximo && (
        <div className="flex flex-col gap-2 rounded-md border border-accent/50 px-3 py-2">
          <p className="text-sm text-text">Saiu episódio novo desde que você ficou em dia.</p>
          <Episodios progresso={p} temporadas={temporadas} acoes={acoes} />
        </div>
      )}

      {!concluido && p.chegouAoFim && (
        <div className="flex flex-wrap items-center gap-3 rounded-md border border-accent/50 px-3 py-2">
          <p className="text-sm text-text">
            {emAndamento ? "Você viu tudo o que já saiu." : "Você chegou ao fim."}
          </p>
          {emAndamento ? (
            <Button size="sm" disabled={acoes.pendente} onClick={acoes.onConcluirHoje}>
              Ficar em dia
            </Button>
          ) : acoes.onAbrirConcluir ? (
            <Button size="sm" disabled={acoes.pendente} onClick={acoes.onAbrirConcluir}>
              Concluir…
            </Button>
          ) : (
            <Button size="sm" disabled={acoes.pendente} onClick={acoes.onConcluirHoje}>
              Concluir hoje
            </Button>
          )}
        </div>
      )}

      {!concluido && p.podeAtualizar && !p.chegouAoFim && tipo === "serie" && (
        <Episodios progresso={p} temporadas={temporadas} acoes={acoes} />
      )}
      {!concluido && p.podeAtualizar && tipo === "livro" && (
        <FormularioLivro key={`${registro.atualizadoEm}`} progresso={p} acoes={acoes} />
      )}
      {!concluido && tipo === "filme" && <FormularioFilme key={`${registro.atualizadoEm}`} progresso={p} acoes={acoes} />}
    </div>
  );
}

function BarraProgresso({ progresso }: { progresso: Progresso }) {
  const f = fracao(progresso);
  const texto = descreverProgresso(progresso);
  return (
    <div className="flex flex-col gap-1.5">
      <p className="text-sm text-text">{texto}</p>
      {f !== null && (
        <div
          role="progressbar"
          aria-label="Progresso"
          aria-valuemin={0}
          aria-valuemax={100}
          aria-valuenow={Math.round(f * 100)}
          aria-valuetext={texto}
          className="h-1.5 overflow-hidden rounded-full bg-surface-raised"
        >
          <div className="h-full rounded-full bg-accent transition-[width]" style={{ width: `${f * 100}%` }} />
        </div>
      )}
    </div>
  );
}

// ---------- Série ----------

function Episodios({ progresso, temporadas, acoes }: { progresso: Progresso; temporadas: TemporadaSimples[]; acoes: AcoesProgresso }) {
  const [indo, setIndo] = useState(false);
  const valor = numero(progresso.valor) ?? 0;
  if (!progresso.proximo) return null;
  const proximo = { temporada: Number(progresso.proximo.temporada), episodio: Number(progresso.proximo.episodio) };

  const fimTemporada = fimDaTemporada(temporadas, proximo.temporada);
  const temporadaInteira = fimTemporada > valor + 1;

  if (indo) {
    return <IrParaEpisodio temporadas={temporadas} atual={proximo} acoes={acoes} onFechar={() => setIndo(false)} />;
  }

  return (
    <div className="flex flex-wrap gap-2">
      <Button disabled={acoes.pendente} onClick={() => acoes.onAtualizar(valor + 1, null, null, `Assistiu ${formatarEpisodio(proximo)}.`)}>
        Assisti {formatarEpisodio(proximo)}
      </Button>
      {temporadaInteira && (
        <Button
          variant="outline"
          disabled={acoes.pendente}
          onClick={() => acoes.onAtualizar(fimTemporada, null, null, `Temporada ${proximo.temporada} inteira marcada.`)}
        >
          Temporada {proximo.temporada} inteira
        </Button>
      )}
      <Button variant="ghost" disabled={acoes.pendente} onClick={() => setIndo(true)}>
        Outro episódio…
      </Button>
    </div>
  );
}

function IrParaEpisodio({
  temporadas,
  atual,
  acoes,
  onFechar,
}: {
  temporadas: TemporadaSimples[];
  atual: { temporada: number | string; episodio: number | string };
  acoes: AcoesProgresso;
  onFechar: () => void;
}) {
  const id = useId();
  const [temporada, setTemporada] = useState(Number(atual.temporada));
  const [episodio, setEpisodio] = useState(String(atual.episodio));
  const maximo = temporadas.find((t) => t.numero === temporada)?.totalEpisodios ?? 1;
  const ep = Number(episodio);
  const valido = Number.isInteger(ep) && ep >= 1 && ep <= maximo;

  return (
    <form
      className="flex flex-wrap items-end gap-3"
      onSubmit={(e) => {
        e.preventDefault();
        if (!valido) return;
        acoes.onAtualizar(episodioAbsoluto(temporadas, temporada, ep), null, null,
          `Viu até T${temporada} E${String(ep).padStart(2, "0")}.`);
      }}
      onKeyDown={(e) => e.key === "Escape" && onFechar()}
    >
      <div className="flex flex-col gap-1">
        <label htmlFor={`${id}-t`} className="text-xs text-text-secondary">Temporada</label>
        <select id={`${id}-t`} autoFocus value={temporada} onChange={(e) => { setTemporada(Number(e.target.value)); setEpisodio("1"); }}
          className={`${CLASSE_ENTRADA} py-2`}>
          {temporadas.map((t) => (
            <option key={t.numero} value={t.numero}>T{t.numero}</option>
          ))}
        </select>
      </div>
      <div className="flex flex-col gap-1">
        <label htmlFor={`${id}-e`} className="text-xs text-text-secondary">Vi até o episódio (de {maximo})</label>
        <input id={`${id}-e`} type="number" inputMode="numeric" min={1} max={maximo} required value={episodio}
          onChange={(e) => setEpisodio(e.target.value)} aria-invalid={!valido || undefined} className={`${CLASSE_ENTRADA} w-24 py-2`} />
      </div>
      <Button type="submit" disabled={acoes.pendente || !valido}>Salvar</Button>
      <Button type="button" variant="ghost" disabled={acoes.pendente} onClick={onFechar}>Cancelar</Button>
    </form>
  );
}

// ---------- Livro ----------

/** Converte a posição ao trocar entre páginas e %, quando o total de páginas é conhecido. */
function converter(valor: number, de: ModoProgresso, para: ModoProgresso, paginas: number | null): number {
  if (de === para) return valor;
  if (paginas && de === "paginas" && para === "percentual") return Math.min(100, Math.round((valor / paginas) * 100));
  if (paginas && de === "percentual" && para === "paginas") return Math.round((valor * paginas) / 100);
  return 0;
}

function FormularioLivro({ progresso, acoes }: { progresso: Progresso; acoes: AcoesProgresso }) {
  const id = useId();
  const atual = numero(progresso.valor) ?? 0;
  const paginasEdicao = progresso.modo === "paginas" ? numero(progresso.total) : null;
  const [modo, setModo] = useState<ModoProgresso>(progresso.modo);
  const [texto, setTexto] = useState(String(atual));
  const [editandoTotal, setEditandoTotal] = useState(false);
  const [totalTexto, setTotalTexto] = useState(paginasEdicao ? String(paginasEdicao) : "");

  const total = modo === "percentual" ? 100 : modo === "paginas" ? (editandoTotal ? Number(totalTexto) || null : paginasEdicao) : null;
  const valor = Number(texto);
  const valido = texto !== "" && Number.isInteger(valor) && valor >= 0 && (total === null || valor <= total);
  const totalValido = !editandoTotal || (Number.isInteger(Number(totalTexto)) && Number(totalTexto) >= 1);
  const unidade = modo === "paginas" ? "Página" : modo === "percentual" ? "Porcentagem" : "Minutos ouvidos";

  return (
    <form
      className="flex flex-col gap-3"
      onSubmit={(e) => {
        e.preventDefault();
        if (!valido || !totalValido) return;
        const novoTotal = editandoTotal && modo === "paginas" ? Number(totalTexto) : null;
        acoes.onAtualizar(valor, modo === progresso.modo ? null : modo, novoTotal, "Progresso salvo.");
      }}
    >
      {progresso.modosDisponiveis.length > 1 && (
        <div className="flex flex-wrap gap-2" role="radiogroup" aria-label="Contar por">
          {progresso.modosDisponiveis.map((m) => (
            <label
              key={m}
              className="cursor-pointer rounded-full border border-border px-3 py-1 text-sm text-text-secondary has-checked:border-accent has-checked:text-accent-text has-focus-visible:ring-2 has-focus-visible:ring-accent/60"
            >
              <input
                type="radio"
                name={`${id}-modo`}
                value={m}
                checked={modo === m}
                onChange={() => {
                  setTexto(String(converter(Number(texto) || 0, modo, m, paginasEdicao)));
                  setModo(m);
                }}
                className="sr-only"
              />
              {m === "minutos" ? "Minutos (audiolivro)" : ROTULO_MODO[m]}
            </label>
          ))}
        </div>
      )}

      <div className="flex flex-wrap items-end gap-3">
        <div className="flex flex-col gap-1">
          <label htmlFor={`${id}-valor`} className="text-xs text-text-secondary">
            {unidade}
            {total !== null && ` (de ${total.toLocaleString("pt-BR")})`}
          </label>
          <input
            id={`${id}-valor`}
            type="number"
            inputMode="numeric"
            min={0}
            max={total ?? undefined}
            required
            value={texto}
            onChange={(e) => setTexto(e.target.value)}
            aria-invalid={!valido || undefined}
            className={`${CLASSE_ENTRADA} w-28 py-2`}
          />
        </div>
        {editandoTotal && (
          <div className="flex flex-col gap-1">
            <label htmlFor={`${id}-total`} className="text-xs text-text-secondary">Páginas da sua edição</label>
            <input
              id={`${id}-total`}
              type="number"
              inputMode="numeric"
              min={1}
              required
              autoFocus
              value={totalTexto}
              onChange={(e) => setTotalTexto(e.target.value)}
              aria-invalid={!totalValido || undefined}
              className={`${CLASSE_ENTRADA} w-28 py-2`}
            />
          </div>
        )}
        <Button type="submit" variant="outline" disabled={acoes.pendente || !valido || !totalValido}>
          Salvar
        </Button>
      </div>

      {modo === "paginas" && !editandoTotal && (
        <p className="text-xs text-text-secondary">
          {paginasEdicao ? `Edição com ${paginasEdicao.toLocaleString("pt-BR")} páginas.` : "Sem número de páginas."}{" "}
          <button type="button" onClick={() => setEditandoTotal(true)} className="rounded text-accent-text underline-offset-4 outline-none hover:underline focus-visible:ring-2 focus-visible:ring-accent/60">
            {paginasEdicao ? "Minha edição é diferente" : "Informar"}
          </button>
        </p>
      )}
    </form>
  );
}

// ---------- Filme ----------

function FormularioFilme({ progresso, acoes }: { progresso: Progresso; acoes: AcoesProgresso }) {
  const id = useId();
  const total = numero(progresso.total);
  const atual = numero(progresso.valor) ?? 0;
  const [texto, setTexto] = useState(atual ? formatarMinutos(atual).replace(" h ", ":").replace(" min", "") : "");
  const minutos = lerMinutos(texto);
  const valido = minutos !== null && (total === null || minutos <= total);

  return (
    <div className="flex flex-col gap-3">
      <div className="flex flex-wrap gap-2">
        {/* Caminho principal (M6): um toque. */}
        <Button disabled={acoes.pendente} onClick={acoes.onConcluirHoje}>
          Assisti
        </Button>
      </div>
      <form
        className="flex flex-wrap items-end gap-3"
        onSubmit={(e) => {
          e.preventDefault();
          if (valido) acoes.onAtualizar(minutos, null, null, `Parou em ${formatarMinutos(minutos)}.`);
        }}
      >
        <div className="flex flex-col gap-1">
          <label htmlFor={id} className="text-xs text-text-secondary">
            Parei em (h:mm){total !== null && ` · o filme tem ${formatarMinutos(total)}`}
          </label>
          <input
            id={id}
            inputMode="numeric"
            placeholder="1:05"
            value={texto}
            onChange={(e) => setTexto(e.target.value)}
            aria-invalid={(texto !== "" && !valido) || undefined}
            className={`${CLASSE_ENTRADA} w-28 py-2`}
          />
        </div>
        <Button type="submit" variant="outline" disabled={acoes.pendente || !valido}>
          Salvar
        </Button>
      </form>
    </div>
  );
}
