"use client";

import { useEffect, useId, useRef, useState, useTransition, type KeyboardEvent } from "react";
import { CLASSE_ENTRADA } from "@/components/formulario";
import { Icones } from "@/components/icones";
import { Button } from "@/components/ui/button";
import {
  LIMITE_TEXTO,
  formatarAncora,
  renderizarMarkdown,
  type Ancora,
  type Anotacao,
  type Anotacoes,
  type TipoAnotacao,
} from "@/lib/anotacoes";
import {
  episodioAbsoluto,
  formatarMomento,
  lerMinutos,
  nomeCiclo,
  numero,
  type ModoProgresso,
  type Registro,
  type TemporadaSimples,
  type Verbos,
} from "@/lib/biblioteca";
import { cn } from "@/lib/utils";
import { criarAnotacao, editarAnotacao, listarAnotacoes, removerAnotacao, type ResultadoAnotacao } from "./acoes";

type Edicao = { tipo: "nova"; anotacao: TipoAnotacao } | { tipo: "editar"; id: string } | { tipo: "remover"; id: string };
export type Corpo = { texto: string; spoiler: boolean; ancora: { modo: ModoProgresso; valor: number } | null };

/**
 * Minhas anotações (docs/03 §2.5): linha do tempo das anotações "durante", ancoradas, e a
 * final de cada ciclo em destaque. O que está selado (spoiler ou à frente do ponto atual)
 * abre com um toque, só nesta visita (docs/04 §3).
 */
export function MinhasAnotacoes({
  obraId,
  registro,
  verbos,
  temporadas,
  inicial,
  recarregar = 0,
}: {
  obraId: string;
  registro: Registro;
  verbos: Verbos;
  temporadas: TemporadaSimples[];
  inicial: Anotacoes | null;
  /** Muda quando alguém de fora (o ritual) criou uma anotação. */
  recarregar?: number;
}) {
  const idTitulo = useId();
  const [anotacoes, setAnotacoes] = useState<Anotacao[]>(inicial?.anotacoes ?? []);
  const [edicao, setEdicao] = useState<Edicao | null>(null);
  const [abertas, setAbertas] = useState<Set<string>>(new Set());
  const [erro, setErro] = useState<{ mensagem: string; campos?: Record<string, string[]> } | null>(null);
  const [aviso, setAviso] = useState("");
  const [pendente, iniciar] = useTransition();
  const chaves = useRef(new Map<string, string>());
  const tituloRef = useRef<HTMLHeadingElement>(null);

  // O selo depende do progresso e do status: quando o registro muda, a lista é relida.
  const versao = registro.atualizadoEm;
  const primeira = useRef(true);
  useEffect(() => {
    if (primeira.current) {
      primeira.current = false;
      return;
    }
    iniciar(async () => {
      const lista = await listarAnotacoes(obraId);
      if (lista) setAnotacoes(lista.anotacoes);
    });
  }, [versao, recarregar, obraId]);

  const cicloAtual = Number(registro.ciclos[0]?.numero ?? 1);
  const temFinal = anotacoes.some((a) => a.tipo === "final" && Number(a.ciclo) === cicloAtual);
  const variosCiclos = registro.ciclos.length > 1;

  function executar(intencao: string, acao: (chave: string) => Promise<ResultadoAnotacao>, sucesso: string, aplicar: (a: Anotacao | null) => void) {
    const chave = chaves.current.get(intencao) ?? crypto.randomUUID();
    chaves.current.set(intencao, chave);
    setErro(null);
    iniciar(async () => {
      const resultado = await acao(chave);
      if (resultado.ok || resultado.definitivo) chaves.current.delete(intencao);
      if (resultado.ok) {
        aplicar(resultado.anotacao);
        setEdicao(null);
        setAviso(sucesso);
        tituloRef.current?.focus();
        // A posição na lista (e o selo) segue a ordem da API.
        const lista = await listarAnotacoes(obraId);
        if (lista) setAnotacoes(lista.anotacoes);
      } else {
        setErro({ mensagem: resultado.mensagem, campos: resultado.campos });
      }
    });
  }

  const criar = (tipo: TipoAnotacao, corpo: Corpo) =>
    executar(`nova:${tipo}:${JSON.stringify(corpo)}`, (chave) => criarAnotacao(obraId, registro.id, tipo, corpo, chave),
      "Anotação salva.", (a) => a && setAnotacoes((lista) => [a, ...lista]));

  const editar = (id: string, corpo: Corpo) =>
    executar(`editar:${id}:${JSON.stringify(corpo)}`, (chave) => editarAnotacao(obraId, id, corpo, chave),
      "Anotação atualizada.", (a) => a && setAnotacoes((lista) => lista.map((x) => (x.id === id ? a : x))));

  const remover = (id: string) =>
    executar(`remover:${id}`, (chave) => removerAnotacao(obraId, id, chave),
      "Anotação apagada.", () => setAnotacoes((lista) => lista.filter((x) => x.id !== id)));

  const ancoraAtual: Ancora = {
    modo: registro.progresso.modo,
    valor: registro.progresso.valor,
    episodio: registro.progresso.ultimo,
  };

  const grupos = new Map<number, Anotacao[]>();
  for (const a of anotacoes) {
    const n = Number(a.ciclo);
    grupos.set(n, [...(grupos.get(n) ?? []), a]);
  }

  return (
    <section aria-labelledby={idTitulo} className="flex max-w-prose flex-col gap-4 rounded-md border border-border bg-surface p-4 sm:p-5">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h2 id={idTitulo} ref={tituloRef} tabIndex={-1} className="wordmark text-base text-text outline-none">
          Minhas anotações
        </h2>
        {edicao?.tipo !== "nova" && (
          <div className="flex flex-wrap gap-2">
            {registro.status === "concluido" && !temFinal && (
              <Button size="sm" disabled={pendente} onClick={() => setEdicao({ tipo: "nova", anotacao: "final" })}>
                Escrever a anotação final
              </Button>
            )}
            <Button size="sm" variant="outline" disabled={pendente} onClick={() => setEdicao({ tipo: "nova", anotacao: "durante" })}>
              <Icones.anotar aria-hidden />
              Anotar
            </Button>
          </div>
        )}
      </div>

      <p role="status" className="sr-only">{aviso}</p>
      {erro && !edicao && (
        <p role="alert" className="rounded-md border border-danger/50 px-3 py-2 text-sm text-danger">{erro.mensagem}</p>
      )}

      {edicao?.tipo === "nova" && (
        <EditorAnotacao
          tipo={edicao.anotacao}
          ancoraPadrao={edicao.anotacao === "durante" ? ancoraAtual : null}
          total={numero(registro.progresso.total)}
          temporadas={temporadas}
          pendente={pendente}
          erro={erro}
          onSalvar={(corpo) => criar(edicao.anotacao, corpo)}
          onCancelar={() => {
            setEdicao(null);
            setErro(null);
          }}
        />
      )}

      {anotacoes.length === 0 && edicao?.tipo !== "nova" ? (
        <p className="text-sm text-text-secondary">
          Nenhuma anotação ainda. Guarde uma ideia, uma citação ou o que sentiu, presa ao ponto em que você está.
        </p>
      ) : (
        [...grupos.entries()].map(([ciclo, doCiclo]) => (
          <div key={ciclo} className="flex flex-col gap-3">
            {variosCiclos && <h3 className="text-sm font-medium text-text-secondary">{nomeCiclo(ciclo, verbos)}</h3>}
            <ol className="flex flex-col">
              {doCiclo.map((a) => (
                <ItemAnotacao
                  key={a.id}
                  anotacao={a}
                  aberta={abertas.has(a.id)}
                  onAbrir={() => setAbertas((s) => new Set(s).add(a.id))}
                  edicao={edicao}
                  setEdicao={(e) => {
                    setEdicao(e);
                    setErro(null);
                  }}
                  pendente={pendente}
                  erro={erro}
                  total={numero(registro.progresso.total)}
                  temporadas={temporadas}
                  modoAtual={registro.progresso.modo}
                  onEditar={editar}
                  onRemover={remover}
                />
              ))}
            </ol>
          </div>
        ))
      )}
    </section>
  );
}

function ItemAnotacao({
  anotacao: a,
  aberta,
  onAbrir,
  edicao,
  setEdicao,
  pendente,
  erro,
  total,
  temporadas,
  modoAtual,
  onEditar,
  onRemover,
}: {
  anotacao: Anotacao;
  aberta: boolean;
  onAbrir: () => void;
  edicao: Edicao | null;
  setEdicao: (e: Edicao | null) => void;
  pendente: boolean;
  erro: { mensagem: string; campos?: Record<string, string[]> } | null;
  total: number | null;
  temporadas: TemporadaSimples[];
  modoAtual: ModoProgresso;
  onEditar: (id: string, corpo: Corpo) => void;
  onRemover: (id: string) => void;
}) {
  const final = a.tipo === "final";
  const selada = a.selo !== null && !aberta;
  const editando = edicao?.tipo === "editar" && edicao.id === a.id;
  const removendo = edicao?.tipo === "remover" && edicao.id === a.id;

  // O botão do selo some ao abrir: o foco passa para o texto revelado.
  const textoRef = useRef<HTMLDivElement>(null);
  const focarAoAbrir = useRef(false);
  useEffect(() => {
    if (aberta && focarAoAbrir.current) {
      focarAoAbrir.current = false;
      textoRef.current?.focus();
    }
  }, [aberta]);

  return (
    <li
      className={cn(
        "flex gap-3 border-b border-border py-3 first:pt-0 last:border-b-0 last:pb-0",
        final && "rounded-md border border-accent/50 bg-accent/5 p-3 first:pt-3 last:border-b last:pb-3",
      )}
    >
      {!final && (
        <span className="w-14 shrink-0 pt-0.5 text-xs text-text-secondary tabular-nums">{a.ancora ? formatarAncora(a.ancora) : ""}</span>
      )}
      <div className="flex min-w-0 flex-1 flex-col gap-2">
        {final && !editando && <p className="text-xs font-medium tracking-wide text-accent-text uppercase">Anotação final</p>}
        {editando ? (
          <EditorAnotacao
            tipo={a.tipo}
            inicial={a}
            ancoraPadrao={a.ancora}
            total={a.ancora?.modo === modoAtual ? total : null}
            temporadas={temporadas}
            pendente={pendente}
            erro={erro}
            onSalvar={(corpo) => onEditar(a.id, corpo)}
            onCancelar={() => setEdicao(null)}
          />
        ) : selada ? (
          <button
            type="button"
            onClick={() => {
              focarAoAbrir.current = true;
              onAbrir();
            }}
            className="flex items-center gap-3 rounded-md bg-spoiler-cover px-3 py-3 text-left text-sm text-text-secondary outline-none hover:text-text focus-visible:ring-2 focus-visible:ring-accent/60"
          >
            <Icones.selo aria-hidden className="size-5 shrink-0" strokeWidth={1.5} />
            <span>
              {a.selo === "spoiler" ? "Selado: contém spoiler." : "De um ponto à frente do seu progresso."}{" "}
              <span className="underline underline-offset-4">Toque para abrir</span>
            </span>
          </button>
        ) : (
          <>
            <div ref={textoRef} tabIndex={-1} className="flex flex-col gap-2 rounded text-sm leading-relaxed break-words text-text outline-none focus-visible:ring-2 focus-visible:ring-accent/60">
              {renderizarMarkdown(a.texto)}
            </div>
          </>
        )}

        {!editando && (
          <div className="flex flex-wrap items-center gap-x-3 gap-y-1 text-xs text-text-tertiary">
            <span>{formatarMomento(a.criadaEm)}</span>
            {a.editada && <span>editado</span>}
            {a.spoiler && <span className="text-text-secondary">spoiler</span>}
            {removendo ? (
              <span className="flex items-center gap-2" role="group" aria-label="Confirmar exclusão">
                <span className="text-text-secondary">Apagar esta anotação?</span>
                <Button size="sm" variant="outline" disabled={pendente} onClick={() => onRemover(a.id)} className="h-7 border-danger/60 text-danger">
                  Apagar
                </Button>
                <Button size="sm" variant="ghost" autoFocus disabled={pendente} onClick={() => setEdicao(null)} className="h-7">
                  Cancelar
                </Button>
              </span>
            ) : (
              !selada && (
                <span className="flex gap-2 sm:ml-auto">
                  <button type="button" disabled={pendente} onClick={() => setEdicao({ tipo: "editar", id: a.id })} className={CLASSE_LINK}>
                    Editar
                  </button>
                  <button type="button" disabled={pendente} onClick={() => setEdicao({ tipo: "remover", id: a.id })} className={CLASSE_LINK}>
                    Apagar
                  </button>
                </span>
              )
            )}
          </div>
        )}
      </div>
    </li>
  );
}

const CLASSE_LINK =
  "rounded text-text-secondary underline-offset-4 outline-none hover:text-text hover:underline focus-visible:ring-2 focus-visible:ring-accent/60 disabled:opacity-60";

/** Editor com markdown básico (botões e Ctrl+B / Ctrl+I), contador, marca de spoiler e âncora. */
export function EditorAnotacao({
  tipo,
  rotuloCancelar = "Cancelar",
  inicial,
  ancoraPadrao,
  total,
  temporadas,
  pendente,
  erro,
  onSalvar,
  onCancelar,
}: {
  tipo: TipoAnotacao;
  rotuloCancelar?: string;
  inicial?: Anotacao;
  ancoraPadrao: Ancora | null;
  total: number | null;
  temporadas: TemporadaSimples[];
  pendente: boolean;
  erro: { mensagem: string; campos?: Record<string, string[]> } | null;
  onSalvar: (corpo: Corpo) => void;
  onCancelar: () => void;
}) {
  const id = useId();
  const textoRef = useRef<HTMLTextAreaElement>(null);
  const [texto, setTexto] = useState(inicial?.texto ?? "");
  const [spoiler, setSpoiler] = useState(inicial?.spoiler ?? false);
  const [mudandoAncora, setMudandoAncora] = useState(false);
  const [ancoraTexto, setAncoraTexto] = useState(ancoraPadrao ? textoDaAncora(ancoraPadrao) : "");
  const [temporada, setTemporada] = useState(Number(ancoraPadrao?.episodio?.temporada ?? temporadas[0]?.numero ?? 1));

  const limite = LIMITE_TEXTO[tipo];
  const restante = limite - texto.trim().length;
  const modo = ancoraPadrao?.modo;
  const valorAncora = mudandoAncora && modo ? lerAncora(modo, ancoraTexto, temporada, temporadas) : null;
  const ancoraValida = !mudandoAncora || (valorAncora !== null && valorAncora >= 0 && (total === null || valorAncora <= total));
  const valido = texto.trim().length > 0 && restante >= 0 && ancoraValida;
  const erroTexto = erro?.campos?.texto?.[0];
  const erroAncora = erro?.campos?.ancora?.[0];

  function envolver(antes: string, depois = antes) {
    const campo = textoRef.current;
    if (!campo) return;
    const { selectionStart: i, selectionEnd: f } = campo;
    const novo = texto.slice(0, i) + antes + texto.slice(i, f) + depois + texto.slice(f);
    setTexto(novo);
    requestAnimationFrame(() => {
      campo.focus();
      campo.setSelectionRange(i + antes.length, f + antes.length);
    });
  }

  function citar() {
    const campo = textoRef.current;
    if (!campo) return;
    const inicio = texto.lastIndexOf("\n", campo.selectionStart - 1) + 1;
    setTexto(texto.slice(0, inicio) + "> " + texto.slice(inicio));
    requestAnimationFrame(() => campo.focus());
  }

  function teclas(e: KeyboardEvent<HTMLTextAreaElement>) {
    if (!(e.ctrlKey || e.metaKey)) {
      if (e.key === "Escape") onCancelar();
      return;
    }
    if (e.key === "b") envolver("**");
    else if (e.key === "i") envolver("_");
    else if (e.key === "Enter") salvar();
    else return;
    e.preventDefault();
  }

  function salvar() {
    if (!valido || pendente) return;
    onSalvar({
      texto,
      spoiler,
      ancora: mudandoAncora && modo && valorAncora !== null ? { modo, valor: valorAncora } : null,
    });
  }

  return (
    <form
      className="flex flex-col gap-3"
      onSubmit={(e) => {
        e.preventDefault();
        salvar();
      }}
    >
      <div className="flex flex-col gap-1.5">
        <div className="flex items-center justify-between gap-2">
          <label htmlFor={`${id}-texto`} className="text-sm text-text">
            {tipo === "final" ? "Anotação final" : "Anotação"}
          </label>
          <div role="toolbar" aria-label="Formatação" className="flex gap-1">
            <BotaoFormato rotulo="Negrito (Ctrl+B)" onClick={() => envolver("**")}><b>N</b></BotaoFormato>
            <BotaoFormato rotulo="Itálico (Ctrl+I)" onClick={() => envolver("_")}><i>I</i></BotaoFormato>
            <BotaoFormato rotulo="Citação" onClick={citar}>“</BotaoFormato>
          </div>
        </div>
        <textarea
          id={`${id}-texto`}
          ref={textoRef}
          autoFocus
          rows={tipo === "final" ? 8 : 4}
          value={texto}
          onChange={(e) => setTexto(e.target.value)}
          onKeyDown={teclas}
          aria-invalid={restante < 0 || !!erroTexto || undefined}
          aria-describedby={`${id}-contador${erroTexto ? ` ${id}-erro-texto` : ""}`}
          className={cn(CLASSE_ENTRADA, "resize-y text-sm leading-relaxed")}
          placeholder={tipo === "final" ? "O que ficou desta obra para você?" : "Uma ideia, uma citação, o que sentiu…"}
        />
        <div className="flex justify-between gap-2 text-xs">
          <span id={`${id}-erro-texto`} className="text-danger">{erroTexto}</span>
          <span id={`${id}-contador`} aria-live="polite" className={cn("tabular-nums", restante < 0 ? "text-danger" : "text-text-tertiary")}>
            {restante < 0 ? `${-restante} acima do limite` : `${restante.toLocaleString("pt-BR")} restantes`}
          </span>
        </div>
      </div>

      {ancoraPadrao && (
        <div className="flex flex-wrap items-end gap-3 text-sm">
          {mudandoAncora ? (
            <CampoAncora
              id={id}
              modo={ancoraPadrao.modo}
              texto={ancoraTexto}
              setTexto={setAncoraTexto}
              temporada={temporada}
              setTemporada={setTemporada}
              temporadas={temporadas}
              total={total}
              invalido={!ancoraValida || !!erroAncora}
            />
          ) : (
            <p className="text-text-secondary">
              Presa em <span className="text-text">{formatarAncora(ancoraPadrao)}</span>.{" "}
              <button type="button" onClick={() => setMudandoAncora(true)} className="rounded text-accent-text underline-offset-4 outline-none hover:underline focus-visible:ring-2 focus-visible:ring-accent/60">
                Mudar o ponto
              </button>
            </p>
          )}
          {erroAncora && <p className="w-full text-xs text-danger">{erroAncora}</p>}
        </div>
      )}

      <label className="flex items-center gap-2 text-sm text-text">
        <input type="checkbox" checked={spoiler} onChange={(e) => setSpoiler(e.target.checked)} className="size-4 accent-[var(--accent)]" />
        Contém spoiler
      </label>

      {erro && !erroTexto && !erroAncora && <p role="alert" className="text-sm text-danger">{erro.mensagem}</p>}

      <div className="flex flex-wrap gap-2">
        <Button type="submit" disabled={pendente || !valido}>Salvar</Button>
        <Button type="button" variant="ghost" disabled={pendente} onClick={onCancelar}>{rotuloCancelar}</Button>
      </div>
    </form>
  );
}

function BotaoFormato({ rotulo, onClick, children }: { rotulo: string; onClick: () => void; children: React.ReactNode }) {
  return (
    <button
      type="button"
      onClick={onClick}
      aria-label={rotulo}
      title={rotulo}
      className="flex size-7 items-center justify-center rounded text-sm text-text-secondary outline-none hover:bg-surface-raised hover:text-text focus-visible:ring-2 focus-visible:ring-accent/60"
    >
      {children}
    </button>
  );
}

function CampoAncora({
  id,
  modo,
  texto,
  setTexto,
  temporada,
  setTemporada,
  temporadas,
  total,
  invalido,
}: {
  id: string;
  modo: ModoProgresso;
  texto: string;
  setTexto: (t: string) => void;
  temporada: number;
  setTemporada: (t: number) => void;
  temporadas: TemporadaSimples[];
  total: number | null;
  invalido: boolean;
}) {
  if (modo === "episodios") {
    const maximo = temporadas.find((t) => t.numero === temporada)?.totalEpisodios ?? 1;
    return (
      <>
        <div className="flex flex-col gap-1">
          <label htmlFor={`${id}-temporada`} className="text-xs text-text-secondary">Temporada</label>
          <select id={`${id}-temporada`} value={temporada} onChange={(e) => setTemporada(Number(e.target.value))} className={cn(CLASSE_ENTRADA, "py-2")}>
            {temporadas.map((t) => <option key={t.numero} value={t.numero}>T{t.numero}</option>)}
          </select>
        </div>
        <div className="flex flex-col gap-1">
          <label htmlFor={`${id}-ancora`} className="text-xs text-text-secondary">Episódio (de {maximo})</label>
          <input id={`${id}-ancora`} type="number" inputMode="numeric" min={1} max={maximo} autoFocus value={texto}
            onChange={(e) => setTexto(e.target.value)} aria-invalid={invalido || undefined} className={cn(CLASSE_ENTRADA, "w-24 py-2")} />
        </div>
      </>
    );
  }

  const rotulo = modo === "paginas" ? "Página" : modo === "percentual" ? "Porcentagem" : "Minuto (h:mm)";
  return (
    <div className="flex flex-col gap-1">
      <label htmlFor={`${id}-ancora`} className="text-xs text-text-secondary">
        {rotulo}
        {total !== null && modo !== "minutos" && ` (de ${total.toLocaleString("pt-BR")})`}
      </label>
      <input id={`${id}-ancora`} inputMode="numeric" type={modo === "minutos" ? "text" : "number"} min={0} max={total ?? undefined}
        autoFocus value={texto} onChange={(e) => setTexto(e.target.value)} aria-invalid={invalido || undefined}
        className={cn(CLASSE_ENTRADA, "w-28 py-2")} />
    </div>
  );
}

function textoDaAncora(a: Ancora): string {
  const valor = Number(a.valor);
  if (a.modo === "episodios") return String(a.episodio?.episodio ?? valor);
  if (a.modo === "minutos") return `${Math.floor(valor / 60)}:${String(valor % 60).padStart(2, "0")}`;
  return String(valor);
}

function lerAncora(modo: ModoProgresso, texto: string, temporada: number, temporadas: TemporadaSimples[]): number | null {
  if (texto.trim() === "") return null;
  if (modo === "minutos") return lerMinutos(texto);
  const n = Number(texto);
  if (!Number.isInteger(n)) return null;
  return modo === "episodios" ? episodioAbsoluto(temporadas, temporada, n) : n;
}
