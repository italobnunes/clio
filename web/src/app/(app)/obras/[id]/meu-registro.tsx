"use client";

import { useEffect, useId, useRef, useState, useTransition } from "react";
import { SeletorEstrelas } from "@/components/estrelas";
import { Button } from "@/components/ui/button";
import { Dialog, DialogContent } from "@/components/ui/dialog";
import {
  ROTULO_STATUS,
  descreverCiclo,
  formatarMomento,
  nomeCiclo,
  numero,
  verbosDo,
  type DataAproximada,
  type Registro,
  type ModoProgresso,
  type StatusRegistro,
  type TemporadaSimples,
  type Verbos,
} from "@/lib/biblioteca";
import type { SituacaoPublicacao, TipoObra } from "@/lib/obras";
import {
  adicionarABiblioteca,
  avaliar,
  favoritar,
  consumirDeNovo,
  mudarStatus,
  removerDaBiblioteca,
  type ResultadoBiblioteca,
} from "./acoes";
import type { Anotacoes } from "@/lib/anotacoes";
import { GraficoRitmo } from "./grafico-ritmo";
import { MinhasAnotacoes } from "./minhas-anotacoes";
import { PainelAbandonar, PainelConcluir, PainelConfirmacao } from "./paineis";
import { PainelProgresso, type AcoesProgresso } from "./progresso";
import { atualizarProgressoOuGuardar, chamar } from "../../_biblioteca/sincronizar";
import { BotaoLucerna, RitualEncerramento, SeloAclamado } from "./ritual";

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
  titulo,
  tipo,
  temporadas,
  situacao,
  inicial,
  anotacoes,
}: {
  obraId: string;
  titulo: string;
  tipo: TipoObra;
  temporadas: TemporadaSimples[];
  situacao: SituacaoPublicacao | null;
  inicial: Registro | null;
  anotacoes: Anotacoes | null;
}) {
  const verbos = verbosDo(tipo);
  const [registro, setRegistro] = useState(inicial);
  const [painel, setPainel] = useState<Painel | null>(null);
  // Ritual de encerramento: abre logo depois de concluir (docs/04 §1.4).
  const [ritual, setRitual] = useState<{ perguntarData: boolean } | null>(null);
  // A resenha do ritual é uma anotação: a lista de anotações relê quando isto muda.
  const [versaoAnotacoes, setVersaoAnotacoes] = useState(0);
  // O diálogo abre sem DialogTrigger: ao fechar, o foco volta a quem o tinha (ou ao título, se sumiu).
  const voltaFoco = useRef<HTMLElement | null>(null);
  function abrirRitual(perguntarData: boolean) {
    voltaFoco.current = document.activeElement instanceof HTMLElement ? document.activeElement : null;
    setRitual({ perguntarData });
  }
  const [erro, setErro] = useState<string | null>(null);
  const [aviso, setAviso] = useState("");
  // Sem rede, a atualização de progresso fica na fila offline: um aviso, não um erro.
  const [guardada, setGuardada] = useState(false);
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

  function executar(
    intencao: string,
    acao: (chave: string) => Promise<ResultadoBiblioteca>,
    sucesso: string,
    depois?: (r: Registro | null) => void,
    moverFoco = true,
  ) {
    const chave = chaves.current.get(intencao) ?? crypto.randomUUID();
    chaves.current.set(intencao, chave);
    setErro(null);
    iniciar(async () => {
      const resultado = await chamar(() => acao(chave));
      const semResposta = !resultado.ok && resultado.registro === undefined && !resultado.campos;
      if (!semResposta) chaves.current.delete(intencao); // resposta definitiva: a próxima intenção é outra
      if (resultado.ok) {
        setRegistro(resultado.registro);
        setPainel(null);
        setAviso(sucesso);
        if (moverFoco) tituloRef.current?.focus(); // nota e lucerna: o foco fica onde está
        depois?.(resultado.registro);
      } else {
        if (resultado.registro !== undefined) {
          setRegistro(resultado.registro);
          setPainel(null);
        }
        setErro(resultado.mensagem);
        setGuardada(resultado.guardada === true);
      }
    });
  }

  const adicionar = (status: StatusRegistro, data: DataAproximada | null = null) =>
    executar(`adicionar:${status}:${JSON.stringify(data)}`, (chave) => adicionarABiblioteca(obraId, status, data, chave),
      `Adicionada à biblioteca como ${ROTULO_STATUS[status].toLowerCase()}.`,
      () => status === "concluido" && abrirRitual(false));

  const mudar = (r: Registro, para: StatusRegistro, data: DataAproximada | null = null, motivo: string | null = null) =>
    executar(`${r.id}:${r.atualizadoEm}:${para}:${JSON.stringify(data)}:${motivo}`,
      (chave) => mudarStatus(obraId, r.id, para, data, motivo, chave),
      `Status alterado para ${ROTULO_STATUS[para].toLowerCase()}.`,
      () => para === "concluido" && abrirRitual(data === null));

  // Nota e lucerna fora do ritual: PUT, então sem chave de idempotência.
  const avaliarAgora = (r: Registro, nota: number | null) =>
    executar(`${r.id}:nota:${nota}`, () => avaliar(obraId, r.id, nota), nota === null ? "Nota tirada." : `Nota ${String(nota).replace(".", ",")} salva.`, undefined, false);
  const favoritarAgora = (r: Registro, f: boolean) =>
    executar(`${r.id}:favorito:${f}`, () => favoritar(obraId, r.id, f), f ? "Obra favoritada." : "Obra tirada das favoritas.", undefined, false);

  const deNovo = (r: Registro) =>
    executar(`${r.id}:${r.atualizadoEm}:de-novo`, (chave) => consumirDeNovo(obraId, r.id, null, chave),
      `${nomeCiclo(r.ciclos.length + 1, verbos)} começou.`);

  const remover = (r: Registro) =>
    executar(`${r.id}:remover`, (chave) => removerDaBiblioteca(obraId, r.id, chave), "Obra tirada da biblioteca.");

  const progredir = (r: Registro, valor: number, modo: ModoProgresso | null, totalPaginas: number | null, aviso: string) =>
    executar(`${r.id}:${r.atualizadoEm}:progresso:${valor}:${modo}:${totalPaginas}`,
      (chave) => atualizarProgressoOuGuardar({ obraId, registroId: r.id, titulo, valor, modo, totalPaginas }, chave), aviso);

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
        <p
          role={guardada ? "status" : "alert"}
          className={guardada
            ? "rounded-md border border-border px-3 py-2 text-sm text-text-secondary"
            : "rounded-md border border-danger/50 px-3 py-2 text-sm text-danger"}
        >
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
          onAvaliar={(nota) => avaliarAgora(registro, nota)}
          onFavoritar={(f) => favoritarAgora(registro, f)}
          onEncerramento={() => abrirRitual(true)}
        />
      )}
    </section>
    {registro && (
      <MinhasAnotacoes obraId={obraId} registro={registro} verbos={verbos} temporadas={temporadas} inicial={anotacoes} recarregar={versaoAnotacoes} />
    )}
    <Dialog open={ritual !== null && registro !== null} onOpenChange={(aberto) => !aberto && setRitual(null)}>
      <DialogContent
        className="max-w-md"
        onCloseAutoFocus={(e) => {
          e.preventDefault();
          const alvo = voltaFoco.current;
          (alvo?.isConnected ? alvo : tituloRef.current)?.focus();
        }}
      >
        {ritual && registro && (
          <RitualEncerramento
            obraId={obraId}
            titulo={titulo}
            registro={registro}
            tipo={tipo}
            perguntarData={ritual.perguntarData}
            onRegistro={setRegistro}
            onAnotou={() => setVersaoAnotacoes((v) => v + 1)}
            onFechar={() => setRitual(null)}
          />
        )}
      </DialogContent>
    </Dialog>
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
  onAvaliar,
  onFavoritar,
  onEncerramento,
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
  onAvaliar: (nota: number | null) => void;
  onFavoritar: (favorito: boolean) => void;
  onEncerramento: () => void;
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
  if (registro.status === "concluido") botoes.push({ chave: "encerramento", rotulo: "Encerramento…", acao: onEncerramento });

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
      <div className="flex flex-wrap items-end justify-between gap-3">
        {registro.status !== "desejado" ? (
          <SeletorEstrelas
            valor={registro.nota === null ? null : Number(registro.nota)}
            onChange={onAvaliar}
            rotulo="Sua nota"
          />
        ) : (
          <span />
        )}
        <div className="flex flex-wrap items-center gap-2">
          {registro.aclamado && <SeloAclamado compacto />}
          <BotaoLucerna favorito={registro.favorito} pendente={pendente} onTrocar={onFavoritar} compacto />
        </div>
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
              {c.ondeConsumiu.length > 0 && ` · ${c.ondeConsumiu.join(", ")}`}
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

