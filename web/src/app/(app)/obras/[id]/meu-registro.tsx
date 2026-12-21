"use client";

import { useEffect, useId, useRef, useState, useTransition, type ReactNode } from "react";
import { CLASSE_ENTRADA } from "@/components/formulario";
import { Button } from "@/components/ui/button";
import {
  ROTULO_STATUS,
  descreverCiclo,
  formatarMomento,
  hojeIso,
  nomeCiclo,
  numero,
  verbosDo,
  type DataAproximada,
  type PrecisaoData,
  type Registro,
  type ModoProgresso,
  type StatusRegistro,
  type TemporadaSimples,
  type Verbos,
} from "@/lib/biblioteca";
import type { SituacaoPublicacao, TipoObra } from "@/lib/obras";
import {
  adicionarABiblioteca,
  atualizarProgresso,
  consumirDeNovo,
  mudarStatus,
  removerDaBiblioteca,
  type ResultadoBiblioteca,
} from "./acoes";
import type { Anotacoes } from "@/lib/anotacoes";
import { GraficoRitmo } from "./grafico-ritmo";
import { MinhasAnotacoes } from "./minhas-anotacoes";
import { PainelProgresso, type AcoesProgresso } from "./progresso";

type Painel =
  | { tipo: "concluir"; novo: boolean }
  | { tipo: "abandonar" }
  | { tipo: "remover" };

/**
 * "Na minha biblioteca" (docs/03 §2.5): pôr a obra na biblioteca, trocar o status pelas
 * transições que a API anuncia e ver os ciclos. Cada intenção leva uma Idempotency-Key, que
 * se mantém nas novas tentativas até a API responder de forma definitiva.
 */
export function MeuRegistro({
  obraId,
  tipo,
  temporadas,
  situacao,
  inicial,
  anotacoes,
}: {
  obraId: string;
  tipo: TipoObra;
  temporadas: TemporadaSimples[];
  situacao: SituacaoPublicacao | null;
  inicial: Registro | null;
  anotacoes: Anotacoes | null;
}) {
  const verbos = verbosDo(tipo);
  const [registro, setRegistro] = useState(inicial);
  const [painel, setPainel] = useState<Painel | null>(null);
  const [erro, setErro] = useState<string | null>(null);
  const [aviso, setAviso] = useState("");
  const [pendente, iniciar] = useTransition();
  const chaves = useRef(new Map<string, string>());
  const tituloRef = useRef<HTMLHeadingElement>(null);
  const idTitulo = useId();

  // Ao fechar um painel, o botão que o abriu pode ter sumido: o foco volta ao título da seção.
  const focarTitulo = useRef(false);
  function definirPainel(p: Painel | null) {
    setPainel(p);
    focarTitulo.current = p === null;
  }
  useEffect(() => {
    if (painel === null && focarTitulo.current) {
      focarTitulo.current = false;
      tituloRef.current?.focus();
    }
  }, [painel]);

  function executar(intencao: string, acao: (chave: string) => Promise<ResultadoBiblioteca>, sucesso: string) {
    const chave = chaves.current.get(intencao) ?? crypto.randomUUID();
    chaves.current.set(intencao, chave);
    setErro(null);
    iniciar(async () => {
      const resultado = await acao(chave);
      const semResposta = !resultado.ok && resultado.registro === undefined && !resultado.campos;
      if (!semResposta) chaves.current.delete(intencao); // resposta definitiva: a próxima intenção é outra
      if (resultado.ok) {
        setRegistro(resultado.registro);
        setPainel(null);
        setAviso(sucesso);
        tituloRef.current?.focus();
      } else {
        if (resultado.registro !== undefined) {
          setRegistro(resultado.registro);
          setPainel(null);
        }
        setErro(resultado.mensagem);
      }
    });
  }

  const adicionar = (status: StatusRegistro, data: DataAproximada | null = null) =>
    executar(`adicionar:${status}:${JSON.stringify(data)}`, (chave) => adicionarABiblioteca(obraId, status, data, chave),
      `Adicionada à biblioteca como ${ROTULO_STATUS[status].toLowerCase()}.`);

  const mudar = (r: Registro, para: StatusRegistro, data: DataAproximada | null = null, motivo: string | null = null) =>
    executar(`${r.id}:${r.atualizadoEm}:${para}:${JSON.stringify(data)}:${motivo}`,
      (chave) => mudarStatus(obraId, r.id, para, data, motivo, chave),
      `Status alterado para ${ROTULO_STATUS[para].toLowerCase()}.`);

  const deNovo = (r: Registro) =>
    executar(`${r.id}:${r.atualizadoEm}:de-novo`, (chave) => consumirDeNovo(obraId, r.id, null, chave),
      `${nomeCiclo(r.ciclos.length + 1, verbos)} começou.`);

  const remover = (r: Registro) =>
    executar(`${r.id}:remover`, (chave) => removerDaBiblioteca(obraId, r.id, chave), "Obra tirada da biblioteca.");

  const progredir = (r: Registro, valor: number, modo: ModoProgresso | null, totalPaginas: number | null, aviso: string) =>
    executar(`${r.id}:${r.atualizadoEm}:progresso:${valor}:${modo}:${totalPaginas}`,
      (chave) => atualizarProgresso(obraId, r.id, valor, modo, totalPaginas, chave), aviso);

  return (
    <>
    <section aria-labelledby={idTitulo} className="flex max-w-prose flex-col gap-4 rounded-md border border-border bg-surface p-4 sm:p-5">
      <h2 id={idTitulo} ref={tituloRef} tabIndex={-1} className="wordmark text-base text-text outline-none">
        Na minha biblioteca
      </h2>

      <p role="status" className="sr-only">
        {aviso}
      </p>
      {erro && (
        <p role="alert" className="rounded-md border border-danger/50 px-3 py-2 text-sm text-danger">
          {erro}
        </p>
      )}

      {registro === null ? (
        painel?.tipo === "concluir" ? (
          <PainelConcluir
            titulo="Quando terminou?"
            pendente={pendente}
            onConfirmar={(data) => adicionar("concluido", data)}
            onCancelar={() => definirPainel(null)}
          />
        ) : (
          <>
            <p className="text-sm text-text-secondary">Esta obra ainda não está na sua biblioteca.</p>
            <div className="flex flex-wrap gap-2">
              <Button disabled={pendente} onClick={() => adicionar("desejado")}>
                {verbos.quero}
              </Button>
              <Button variant="outline" disabled={pendente} onClick={() => adicionar("em_curso")}>
                {verbos.estou}
              </Button>
              <Button variant="outline" disabled={pendente} onClick={() => setPainel({ tipo: "concluir", novo: true })}>
                {verbos.ja}…
              </Button>
            </div>
          </>
        )
      ) : (
        <ComRegistro
          registro={registro}
          tipo={tipo}
          temporadas={temporadas}
          situacao={situacao}
          verbos={verbos}
          painel={painel}
          pendente={pendente}
          setPainel={definirPainel}
          onProgredir={(valor, modo, total, aviso) => progredir(registro, valor, modo, total, aviso)}
          onMudar={(para, data, motivo) => mudar(registro, para, data, motivo)}
          onDeNovo={() => deNovo(registro)}
          onRemover={() => remover(registro)}
        />
      )}
    </section>
    {registro && (
      <MinhasAnotacoes obraId={obraId} registro={registro} verbos={verbos} temporadas={temporadas} inicial={anotacoes} />
    )}
    </>
  );
}

function ComRegistro({
  registro,
  tipo,
  temporadas,
  situacao,
  onProgredir,
  verbos,
  painel,
  pendente,
  setPainel,
  onMudar,
  onDeNovo,
  onRemover,
}: {
  registro: Registro;
  tipo: TipoObra;
  temporadas: TemporadaSimples[];
  situacao: SituacaoPublicacao | null;
  onProgredir: AcoesProgresso["onAtualizar"];
  verbos: Verbos;
  painel: Painel | null;
  pendente: boolean;
  setPainel: (p: Painel | null) => void;
  onMudar: (para: StatusRegistro, data?: DataAproximada | null, motivo?: string | null) => void;
  onDeNovo: () => void;
  onRemover: () => void;
}) {
  const atual = registro.ciclos[0];
  // Em séries e filmes o botão dourado é o do progresso ("Assisti…"); não disputa com as transições.
  const principal = tipo !== "livro" && registro.status !== "concluido" ? "" : acaoPrincipal(registro);
  const acoesProgresso: AcoesProgresso = {
    pendente,
    onAtualizar: onProgredir,
    onConcluirHoje: () => onMudar("concluido"),
    onAbrirConcluir: () => setPainel({ tipo: "concluir", novo: false }),
  };

  const botoes: { chave: string; rotulo: string; acao: () => void }[] = registro.transicoesPermitidas.map((para) => {
    switch (para) {
      case "em_curso":
        return {
          chave: para,
          rotulo: registro.status === "desejado" || !atual?.inicio ? verbos.comecar : "Retomar",
          acao: () => onMudar("em_curso"),
        };
      case "em_pausa":
        return { chave: para, rotulo: "Pausar", acao: () => onMudar("em_pausa") };
      case "concluido":
        return { chave: para, rotulo: "Concluir…", acao: () => setPainel({ tipo: "concluir", novo: false }) };
      case "abandonado":
        return { chave: para, rotulo: "Abandonar…", acao: () => setPainel({ tipo: "abandonar" }) };
      default:
        return { chave: para, rotulo: para, acao: () => onMudar(para) };
    }
  });
  if (registro.podeConsumirDeNovo) botoes.push({ chave: "de_novo", rotulo: verbos.deNovo, acao: onDeNovo });

  return (
    <>
      <div className="flex flex-wrap items-center gap-x-3 gap-y-1">
        <span className="rounded-full border border-accent/60 px-3 py-1 text-sm text-accent-text">
          {ROTULO_STATUS[registro.status]}
        </span>
        {atual && (
          <span className="text-sm text-text-secondary">
            {registro.ciclos.length > 1 && `${nomeCiclo(atual.numero, verbos)} · `}
            {descreverCiclo(atual)}
          </span>
        )}
      </div>
      {registro.status === "abandonado" && atual?.motivoAbandono && (
        <p className="text-sm text-text-secondary">
          <span className="text-text-tertiary">Por que parou:</span> {atual.motivoAbandono}
        </p>
      )}

      {painel?.tipo === "concluir" ? (
        <PainelConcluir
          titulo="Quando terminou?"
          inicio={atual?.inicio ?? null}
          pendente={pendente}
          onConfirmar={(data) => onMudar("concluido", data)}
          onCancelar={() => setPainel(null)}
        />
      ) : painel?.tipo === "abandonar" ? (
        <PainelAbandonar pendente={pendente} onConfirmar={(motivo) => onMudar("abandonado", null, motivo)} onCancelar={() => setPainel(null)} />
      ) : painel?.tipo === "remover" ? (
        <PainelConfirmacao
          texto="Tirar esta obra da biblioteca apaga todos os ciclos e o histórico dela. Não dá para desfazer."
          rotulo="Tirar da biblioteca"
          pendente={pendente}
          onConfirmar={onRemover}
          onCancelar={() => setPainel(null)}
        />
      ) : (
        <>
          <PainelProgresso registro={registro} tipo={tipo} temporadas={temporadas} situacao={situacao} acoes={acoesProgresso} />
          <div className="flex flex-wrap gap-2">
            {botoes.map((b) => (
              <Button key={b.chave} variant={b.chave === principal ? "default" : "outline"} disabled={pendente} onClick={b.acao}>
                {b.rotulo}
              </Button>
            ))}
            <Button variant="ghost" disabled={pendente} onClick={() => setPainel({ tipo: "remover" })} className="sm:ml-auto">
              Tirar da biblioteca
            </Button>
          </div>
        </>
      )}

      <GraficoRitmo pontos={registro.ritmo} modo={registro.progresso.modo} total={numero(registro.progresso.total)} />
      <Historico registro={registro} verbos={verbos} />
    </>
  );
}

/** O próximo passo mais provável ganha o botão dourado. */
function acaoPrincipal(registro: Registro): string {
  switch (registro.status) {
    case "em_curso":
      return "concluido";
    case "concluido":
      return "de_novo";
    default:
      return "em_curso";
  }
}

function Historico({ registro, verbos }: { registro: Registro; verbos: Verbos }) {
  const numeros = registro.ciclos.length;
  return (
    <div className="flex flex-col gap-2 border-t border-border pt-4">
      <h3 className="text-sm font-medium text-text">
        {numeros > 1 ? `${numeros} ${verbos.ciclo === "vez" ? "vezes" : "leituras"}` : "Histórico"}
      </h3>
      <ol className="flex flex-col gap-1 text-sm">
        {registro.ciclos.map((c) => (
          <li key={c.id} className="flex flex-wrap gap-x-2">
            <span className="text-text">{nomeCiclo(c.numero, verbos)}</span>
            <span className="text-text-secondary">
              {c.status !== "concluido" && `${ROTULO_STATUS[c.status]} · `}
              {descreverCiclo(c)}
            </span>
          </li>
        ))}
      </ol>
      <details className="group text-sm">
        <summary className="cursor-pointer rounded text-text-secondary outline-none hover:text-text focus-visible:ring-2 focus-visible:ring-accent/60">
          Mudanças de status ({registro.eventos.length})
        </summary>
        <ol className="mt-2 flex flex-col gap-1 border-l border-border pl-3">
          {registro.eventos.map((e, i) => (
            <li key={`${e.em}-${i}`} className="text-text-secondary">
              <time dateTime={e.em} className="text-text-tertiary">
                {formatarMomento(e.em)}
              </time>{" "}
              · {e.de ? `${ROTULO_STATUS[e.de]} → ` : "Entrou como "}
              <span className="text-text">{ROTULO_STATUS[e.para]}</span>
              {numeros > 1 && ` (${nomeCiclo(e.ciclo, verbos)})`}
            </li>
          ))}
        </ol>
      </details>
    </div>
  );
}

// ---------- Painéis ----------

function Acoes({ pendente, rotulo, onCancelar, destrutiva }: { pendente: boolean; rotulo: string; onCancelar: () => void; destrutiva?: boolean }) {
  return (
    <div className="flex flex-wrap gap-2">
      <Button type="submit" variant={destrutiva ? "destructive" : "default"} disabled={pendente}>
        {pendente ? "Salvando…" : rotulo}
      </Button>
      <Button type="button" variant="ghost" disabled={pendente} onClick={onCancelar}>
        Cancelar
      </Button>
    </div>
  );
}

function Formulario({ children, onEnviar, onCancelar }: { children: ReactNode; onEnviar: () => void; onCancelar: () => void }) {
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
function PainelConcluir({
  titulo,
  inicio,
  pendente,
  onConfirmar,
  onCancelar,
}: {
  titulo: string;
  inicio?: DataAproximada | null;
  pendente: boolean;
  onConfirmar: (data: DataAproximada) => void;
  onCancelar: () => void;
}) {
  const hoje = hojeIso();
  const [precisao, setPrecisao] = useState<PrecisaoData>("dia");
  const [dia, setDia] = useState(hoje);
  const [mes, setMes] = useState(hoje.slice(0, 7));
  const [ano, setAno] = useState(hoje.slice(0, 4));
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
      <Acoes pendente={pendente} rotulo="Concluir" onCancelar={onCancelar} />
    </Formulario>
  );
}

function PainelAbandonar({ pendente, onConfirmar, onCancelar }: { pendente: boolean; onConfirmar: (motivo: string | null) => void; onCancelar: () => void }) {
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

function PainelConfirmacao({ texto, rotulo, pendente, onConfirmar, onCancelar }: { texto: string; rotulo: string; pendente: boolean; onConfirmar: () => void; onCancelar: () => void }) {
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
