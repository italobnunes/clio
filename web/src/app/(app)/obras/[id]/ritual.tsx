"use client";

import { useEffect, useId, useRef, useState, useTransition, type KeyboardEvent } from "react";
import { Estrelas, SeletorEstrelas } from "@/components/estrelas";
import { CLASSE_ENTRADA } from "@/components/formulario";
import { Icones } from "@/components/icones";
import { Button } from "@/components/ui/button";
import { DialogDescription, DialogTitle } from "@/components/ui/dialog";
import { formatarData, type DataAproximada, type Registro } from "@/lib/biblioteca";
import type { TipoObra } from "@/lib/obras";
import { cn } from "@/lib/utils";
import {
  avaliar,
  corrigirTermino,
  criarAnotacao,
  definirOndeConsumiu,
  favoritar,
  listarAnotacoes,
  listarTagsConsumo,
  type ResultadoBiblioteca,
} from "./acoes";
import { EditorAnotacao, type Corpo } from "./minhas-anotacoes";
import { PainelConcluir } from "./paineis";

type Passo = "nota" | "resenha" | "data" | "onde" | "fim";

const MAXIMO_TAGS = 5;
const NOME_MAXIMO = 30;

/**
 * Ritual de encerramento (docs/04 §1.4): nota e lucerna, resenha final, data de término e onde
 * consumiu, nessa ordem, cada passo pulável. Vive dentro de um diálogo, que quem chama abre
 * logo depois de concluir. A animação de coroa fica para quando houver coroas.
 */
export function RitualEncerramento({
  obraId,
  titulo,
  registro,
  tipo,
  perguntarData,
  onRegistro,
  onAnotou,
  onFechar,
}: {
  obraId: string;
  titulo: string;
  registro: Registro;
  tipo: TipoObra;
  /** A data já foi escolhida ao concluir? Então o passo dela sai. */
  perguntarData: boolean;
  onRegistro: (r: Registro) => void;
  onAnotou?: () => void;
  onFechar: () => void;
}) {
  // Se o ciclo já tem anotação final (série em dia concluída de novo, encerramento reaberto), a resenha sai.
  const [temFinal, setTemFinal] = useState(false);
  const cicloAtual = Number(registro.ciclos[0]?.numero ?? 1);
  useEffect(() => {
    let vivo = true;
    listarAnotacoes(obraId).then((lista) => {
      if (vivo && lista) setTemFinal(lista.anotacoes.some((a) => a.tipo === "final" && Number(a.ciclo) === cicloAtual));
    });
    return () => {
      vivo = false;
    };
  }, [obraId, cicloAtual]);

  const passos: Passo[] = ["nota", ...(temFinal ? [] : ["resenha" as const]), ...(perguntarData ? ["data" as const] : []), "onde", "fim"];
  const [indice, setIndice] = useState(0);
  const [erro, setErro] = useState<{ mensagem: string; campos?: Record<string, string[]> } | null>(null);
  const [pendente, iniciar] = useTransition();
  const chaveResenha = useRef<string | null>(null);
  const passo = passos[indice];
  const ciclo = registro.ciclos[0];
  const assistir = tipo !== "livro";

  function avancar() {
    setErro(null);
    setIndice((i) => Math.min(i + 1, passos.length - 1));
  }

  /** Salva e avança; se a API recusar, fica no passo com a mensagem. */
  function salvar(acao: () => Promise<ResultadoBiblioteca>) {
    setErro(null);
    iniciar(async () => {
      const resultado = await acao();
      if (resultado.ok) {
        if (resultado.registro) onRegistro(resultado.registro);
        avancar();
      } else {
        if (resultado.registro) onRegistro(resultado.registro);
        setErro({ mensagem: resultado.mensagem, campos: resultado.campos });
      }
    });
  }

  const contador = passo === "fim" ? null : `Passo ${indice + 1} de ${passos.length - 1}`;

  return (
    <div className="flex flex-col gap-4">
      <div className="flex flex-col gap-1">
        <DialogTitle>{passo === "fim" ? "Encerramento" : TITULO[passo](assistir)}</DialogTitle>
        <DialogDescription>
          {titulo}
          {contador && ` · ${contador}. Cada passo pode ser pulado.`}
        </DialogDescription>
      </div>

      {passos.length > 2 && passo !== "fim" && (
        <ol aria-hidden className="flex gap-1">
          {passos.slice(0, -1).map((p, i) => (
            <li key={p} className={cn("h-1 flex-1 rounded-full", i <= indice ? "bg-accent" : "bg-border")} />
          ))}
        </ol>
      )}

      {erro && !erro.campos && (
        <p role="alert" className="rounded-md border border-danger/50 px-3 py-2 text-sm text-danger">{erro.mensagem}</p>
      )}

      {passo === "nota" && (
        <PassoNota
          registro={registro}
          pendente={pendente}
          erro={erro?.campos?.nota?.[0]}
          onSalvar={(nota) => (nota === numeroOuNulo(registro.nota) ? avancar() : salvar(() => avaliar(obraId, registro.id, nota)))}
          onPular={avancar}
          favoritarSemAvancar={(f) => {
            setErro(null);
            iniciar(async () => {
              const resultado = await favoritar(obraId, registro.id, f);
              if (resultado.ok && resultado.registro) onRegistro(resultado.registro);
              else if (!resultado.ok) setErro({ mensagem: resultado.mensagem });
            });
          }}
        />
      )}

      {passo === "resenha" && (
        <EditorAnotacao
          tipo="final"
          rotuloCancelar="Pular"
          ancoraPadrao={null}
          total={null}
          temporadas={[]}
          pendente={pendente}
          erro={erro}
          onSalvar={(corpo: Corpo) => {
            chaveResenha.current ??= crypto.randomUUID();
            const chave = chaveResenha.current;
            setErro(null);
            iniciar(async () => {
              const resultado = await criarAnotacao(obraId, registro.id, "final", corpo, chave);
              if (resultado.ok || resultado.definitivo) chaveResenha.current = null;
              if (resultado.ok) {
                onAnotou?.();
                avancar();
              } else {
                setErro({ mensagem: resultado.mensagem, campos: resultado.campos });
              }
            });
          }}
          onCancelar={avancar}
        />
      )}

      {passo === "data" && ciclo && (
        <>
          <PainelConcluir
            titulo={ciclo.fim ? `Ficou registrado: ${formatarData(ciclo.fim)}. Se não foi assim, corrija.` : "Informe a data de término."}
            inicio={ciclo.inicio}
            inicial={ciclo.fim}
            rotulo="Confirmar"
            rotuloCancelar="Pular"
            pendente={pendente}
            onConfirmar={(data: DataAproximada) =>
              mesmaData(data, ciclo.fim) ? avancar() : salvar(() => corrigirTermino(obraId, registro.id, data))
            }
            onCancelar={avancar}
          />
          {erro?.campos?.data && <p role="alert" className="text-sm text-danger">{erro.campos.data[0]}</p>}
        </>
      )}

      {passo === "onde" && (
        <PassoOnde
          tipo={tipo}
          inicial={ciclo?.ondeConsumiu ?? []}
          pendente={pendente}
          erro={erro?.campos?.tags?.[0]}
          onSalvar={(tags) =>
            mesmasTags(tags, ciclo?.ondeConsumiu ?? []) ? avancar() : salvar(() => definirOndeConsumiu(obraId, registro.id, tags))
          }
          onPular={avancar}
        />
      )}

      {passo === "fim" && <Resumo registro={registro} assistir={assistir} onFechar={onFechar} />}
    </div>
  );
}

const TITULO: Record<Exclude<Passo, "fim">, (assistir: boolean) => string> = {
  nota: () => "Que nota você dá?",
  resenha: () => "Sua resenha",
  data: () => "Quando terminou?",
  onde: (assistir) => (assistir ? "Onde assistiu?" : "Onde leu?"),
};

function numeroOuNulo(n: number | string | null | undefined) {
  return n === null || n === undefined ? null : Number(n);
}

function mesmaData(a: DataAproximada, b: DataAproximada | null | undefined) {
  return !!b && a.valor === b.valor && a.precisao === b.precisao;
}

function mesmasTags(a: string[], b: readonly string[]) {
  return a.length === b.length && a.every((t, i) => t === b[i]);
}

function PassoNota({
  registro,
  pendente,
  erro,
  onSalvar,
  onPular,
  favoritarSemAvancar,
}: {
  registro: Registro;
  pendente: boolean;
  erro?: string;
  onSalvar: (nota: number | null) => void;
  onPular: () => void;
  favoritarSemAvancar: (f: boolean) => void;
}) {
  const [nota, setNota] = useState<number | null>(numeroOuNulo(registro.nota));
  const primeiroRef = useRef<HTMLDivElement>(null);
  useEffect(() => {
    primeiroRef.current?.querySelector<HTMLInputElement>("input[type=range]")?.focus();
  }, []);

  return (
    <form
      className="flex flex-col gap-4"
      onSubmit={(e) => {
        e.preventDefault();
        onSalvar(nota);
      }}
    >
      <div ref={primeiroRef}>
        <SeletorEstrelas valor={nota} onChange={setNota} rotulo="Nota, de meia a cinco estrelas" disabled={pendente} />
      </div>
      {nota === 5 && <SeloAclamado />}
      {erro && <p role="alert" className="text-sm text-danger">{erro}</p>}
      <BotaoLucerna favorito={registro.favorito} pendente={pendente} onTrocar={favoritarSemAvancar} />
      <div className="flex flex-wrap gap-2">
        <Button type="submit" disabled={pendente}>{pendente ? "Salvando…" : "Continuar"}</Button>
        <Button type="button" variant="ghost" disabled={pendente} onClick={onPular}>Pular</Button>
      </div>
    </form>
  );
}

/** Favoritar com a lucerna (D7): um botão de alternância, com o estado no aria-pressed. */
export function BotaoLucerna({
  favorito,
  pendente,
  onTrocar,
  compacto,
}: {
  favorito: boolean;
  pendente: boolean;
  onTrocar: (f: boolean) => void;
  compacto?: boolean;
}) {
  return (
    <Button
      type="button"
      variant="outline"
      size={compacto ? "sm" : "default"}
      aria-pressed={favorito}
      // Sem disabled: um botão desabilitado perde o foco. Enquanto salva, o clique é ignorado.
      aria-busy={pendente || undefined}
      onClick={() => !pendente && onTrocar(!favorito)}
      className={cn("self-start", favorito && "border-accent text-accent-text")}
    >
      <Icones.favorito aria-hidden className={cn(favorito && "fill-accent/30")} />
      {favorito ? "Favorita" : "Favoritar"}
    </Button>
  );
}

/** Selo pessoal da nota 5 (docs/04 §5): é meu, não da obra. */
export function SeloAclamado({ compacto }: { compacto?: boolean }) {
  return (
    <p className={cn("flex items-center gap-2 self-start rounded-full border border-accent/60 text-accent-text", compacto ? "px-2 py-0.5 text-xs" : "px-3 py-1 text-sm")}>
      <Icones.estrela aria-hidden className="size-4 fill-accent text-accent" strokeWidth={1.5} />
      {compacto ? "Aclamado" : "Aclamado pelo Clarim de Clio"}
    </p>
  );
}

function PassoOnde({
  tipo,
  inicial,
  pendente,
  erro,
  onSalvar,
  onPular,
}: {
  tipo: TipoObra;
  inicial: readonly string[];
  pendente: boolean;
  erro?: string;
  onSalvar: (tags: string[]) => void;
  onPular: () => void;
}) {
  const id = useId();
  const [sugestoes, setSugestoes] = useState<{ padrao: string[]; minhas: string[] } | null>(null);
  const [escolhidas, setEscolhidas] = useState<string[]>([...inicial]);
  const [nova, setNova] = useState("");
  const [, carregar] = useTransition();
  const grupoRef = useRef<HTMLDivElement>(null);

  useEffect(() => {
    carregar(async () => {
      setSugestoes((await listarTagsConsumo(tipo)) ?? { padrao: [], minhas: [] });
    });
  }, [tipo]);

  const chave = (t: string) => t.normalize("NFD").replace(/\p{M}/gu, "").toLowerCase().replace(/[^\p{L}\p{N}]+/gu, " ").trim();
  const tem = (t: string) => escolhidas.some((e) => chave(e) === chave(t));
  const cheio = escolhidas.length >= MAXIMO_TAGS;
  const extras = escolhidas.filter((e) => ![...(sugestoes?.padrao ?? []), ...(sugestoes?.minhas ?? [])].some((s) => chave(s) === chave(e)));
  const opcoes = [...(sugestoes?.minhas ?? []), ...extras, ...(sugestoes?.padrao ?? [])];

  function trocar(t: string) {
    setEscolhidas((atual) => (atual.some((e) => chave(e) === chave(t)) ? atual.filter((e) => chave(e) !== chave(t)) : [...atual, t]));
  }

  function adicionar() {
    const nome = nova.trim().replace(/\s+/g, " ");
    if (!nome || cheio) return;
    if (!tem(nome)) setEscolhidas((atual) => [...atual, nome]);
    setNova("");
  }

  function teclas(e: KeyboardEvent<HTMLInputElement>) {
    if (e.key === "Enter") {
      e.preventDefault();
      adicionar();
    }
  }

  return (
    <form
      className="flex flex-col gap-4"
      onSubmit={(e) => {
        e.preventDefault();
        onSalvar(escolhidas);
      }}
    >
      {sugestoes === null ? (
        <div className="h-20 animate-pulse rounded-md bg-surface-raised" aria-hidden />
      ) : (
        <div ref={grupoRef} role="group" aria-label={`Escolha até ${MAXIMO_TAGS}`} className="flex flex-wrap gap-2">
          {opcoes.map((t, i) => {
            const marcada = tem(t);
            return (
              <button
                key={t}
                type="button"
                autoFocus={i === 0}
                aria-pressed={marcada}
                disabled={pendente || (!marcada && cheio)}
                onClick={() => trocar(t)}
                className={cn(
                  "rounded-full border px-3 py-1.5 text-sm outline-none transition-colors focus-visible:ring-2 focus-visible:ring-accent/60 disabled:opacity-50",
                  marcada ? "border-accent bg-accent/10 text-accent-text" : "border-border text-text-secondary hover:text-text",
                )}
              >
                {t}
              </button>
            );
          })}
        </div>
      )}

      <div className="flex flex-col gap-1.5">
        <label htmlFor={`${id}-nova`} className="text-sm text-text">Outro lugar</label>
        <div className="flex gap-2">
          <input
            id={`${id}-nova`}
            value={nova}
            maxLength={NOME_MAXIMO}
            disabled={cheio}
            onChange={(e) => setNova(e.target.value)}
            onKeyDown={teclas}
            placeholder={tipo === "livro" ? "Kindle, clube do livro…" : "Casa de amigos, avião…"}
            className={cn(CLASSE_ENTRADA, "min-w-0 flex-1 py-2")}
          />
          <Button type="button" variant="outline" disabled={!nova.trim() || cheio} onClick={adicionar}>
            Adicionar
          </Button>
        </div>
        <p aria-live="polite" className="text-xs text-text-tertiary">
          {escolhidas.length === 0 ? `Até ${MAXIMO_TAGS} lugares.` : `${escolhidas.length} de ${MAXIMO_TAGS}: ${escolhidas.join(", ")}.`}
        </p>
        {erro && <p role="alert" className="text-sm text-danger">{erro}</p>}
      </div>

      <div className="flex flex-wrap gap-2">
        <Button type="submit" disabled={pendente}>{pendente ? "Salvando…" : "Concluir"}</Button>
        <Button type="button" variant="ghost" disabled={pendente} onClick={onPular}>Pular</Button>
      </div>
    </form>
  );
}

function Resumo({ registro, assistir, onFechar }: { registro: Registro; assistir: boolean; onFechar: () => void }) {
  const nota = numeroOuNulo(registro.nota);
  const onde = registro.ciclos[0]?.ondeConsumiu ?? [];
  return (
    <div className="flex flex-col gap-3">
      <p className="text-sm text-text">Tudo guardado na sua biblioteca.</p>
      <ul className="flex flex-col gap-2 text-sm text-text-secondary">
        <li className="flex items-center gap-2">
          {nota !== null ? <Estrelas nota={nota} /> : "Sem nota"}
          {registro.favorito && (
            <span className="flex items-center gap-1 text-accent-text">
              <Icones.favorito aria-hidden className="size-4" /> Favorita
            </span>
          )}
        </li>
        {registro.ciclos[0]?.fim && <li>Terminou em {formatarData(registro.ciclos[0].fim)}</li>}
        {onde.length > 0 && <li>{assistir ? "Assistiu" : "Leu"}: {onde.join(", ")}</li>}
      </ul>
      {registro.aclamado && <SeloAclamado />}
      <Button autoFocus onClick={onFechar} className="self-start">Fechar</Button>
    </div>
  );
}
