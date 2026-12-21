"use client";

import { useRouter } from "next/navigation";
import {
  createContext,
  use,
  useCallback,
  useEffect,
  useId,
  useMemo,
  useRef,
  useState,
  type KeyboardEvent as EventoTeclado,
  type ReactNode,
} from "react";
import { Dialog, DialogContent, DialogDescription, DialogTitle } from "@/components/ui/dialog";
import { Capa } from "@/components/capa";
import { Icones } from "@/components/icones";
import { importarObra } from "@/app/(app)/_catalogo/acoes";
import {
  ROTULO_FONTE,
  descreverResumo,
  formatarAno,
  type Acervo,
  type Busca,
  type ObraExterna,
  type ObraResumo,
  type TipoObra,
} from "@/lib/obras";
import { cn } from "@/lib/utils";

type ContextoBusca = { abrir: () => void };
const Contexto = createContext<ContextoBusca | null>(null);

/** Abre a busca global de qualquer lugar da casca (botões e atalhos). */
export function useBuscaGlobal() {
  const contexto = use(Contexto);
  if (!contexto) throw new Error("useBuscaGlobal precisa estar dentro de <BuscaGlobal>.");
  return contexto;
}

function ehCampoDeTexto(alvo: EventTarget | null) {
  return (
    alvo instanceof HTMLElement &&
    (alvo.isContentEditable || ["INPUT", "TEXTAREA", "SELECT"].includes(alvo.tagName))
  );
}

/**
 * Busca global (docs/03 §2.4): abre com `/` ou Ctrl/Cmd+K. Em tela cheia no celular,
 * flutuante no desktop.
 */
export function BuscaGlobal({ children }: { children: ReactNode }) {
  const [aberta, setAberta] = useState(false);
  const abrir = useCallback(() => setAberta(true), []);

  useEffect(() => {
    function aoTeclar(evento: KeyboardEvent) {
      const atalhoK = evento.key.toLowerCase() === "k" && (evento.ctrlKey || evento.metaKey);
      const atalhoBarra = evento.key === "/" && !evento.ctrlKey && !evento.metaKey && !ehCampoDeTexto(evento.target);
      if (atalhoK || atalhoBarra) {
        evento.preventDefault();
        setAberta(true);
      }
    }
    window.addEventListener("keydown", aoTeclar);
    return () => window.removeEventListener("keydown", aoTeclar);
  }, []);

  const valor = useMemo(() => ({ abrir }), [abrir]);

  return (
    <Contexto value={valor}>
      {children}
      <Dialog open={aberta} onOpenChange={setAberta}>
        <DialogContent
          showCloseButton={false}
          className="flex max-h-[76vh] flex-col gap-0 overflow-hidden p-0 sm:top-[12vh] sm:max-w-xl sm:translate-y-0 max-sm:inset-0 max-sm:h-dvh max-sm:max-h-none max-sm:max-w-none max-sm:translate-x-0 max-sm:translate-y-0 max-sm:rounded-none max-sm:border-0"
        >
          <DialogTitle className="sr-only">Buscar</DialogTitle>
          <DialogDescription className="sr-only">
            Busque livros, filmes e séries. Use as setas para percorrer os resultados e Enter para abrir.
          </DialogDescription>
          {aberta && <PainelBusca fechar={() => setAberta(false)} />}
        </DialogContent>
      </Dialog>
    </Contexto>
  );
}

// ---------- Buscas recentes (só neste navegador) ----------

const CHAVE_RECENTES = "clio:buscas-recentes";
const MAXIMO_RECENTES = 8;

function lerRecentes(): string[] {
  try {
    const salvo = JSON.parse(localStorage.getItem(CHAVE_RECENTES) ?? "[]");
    return Array.isArray(salvo) ? salvo.filter((t): t is string => typeof t === "string").slice(0, MAXIMO_RECENTES) : [];
  } catch {
    return [];
  }
}

function gravarRecentes(termos: string[]) {
  try {
    localStorage.setItem(CHAVE_RECENTES, JSON.stringify(termos));
  } catch {
    // Armazenamento cheio ou bloqueado: as recentes são só conveniência.
  }
}

// ---------- Painel ----------

type Resposta = { acervos: Acervo[]; busca: Busca };
type Estado =
  | { fase: "ocioso" }
  | { fase: "buscando" }
  | { fase: "pronto"; busca: Busca }
  | { fase: "erro" };

/** Última resposta, com a consulta (termo + filtro) que ela atende. */
type Respondida = { chave: string; busca: Busca | null };

/** Uma linha navegável pelo teclado: obra, obra de catálogo externo, busca recente ou "cadastrar à mão". */
type Opcao =
  | { tipo: "obra"; id: string; obra: ObraResumo }
  | { tipo: "externa"; id: string; obra: ObraExterna }
  | { tipo: "recente"; id: string; termo: string }
  | { tipo: "cadastrar"; id: string; termo: string };

const ESPERA_DIGITACAO_MS = 200;

function PainelBusca({ fechar }: { fechar: () => void }) {
  const router = useRouter();
  const idBase = useId();
  const idLista = `${idBase}-lista`;
  const [termo, setTermo] = useState("");
  const [filtro, setFiltro] = useState<TipoObra | null>(null);
  const [acervos, setAcervos] = useState<Acervo[]>([]);
  const [respondida, setRespondida] = useState<Respondida | null>(null);
  // O painel só monta no navegador, depois de abrir o diálogo: dá para ler o localStorage já.
  const [recentes, setRecentes] = useState<string[]>(lerRecentes);
  const [ativa, setAtiva] = useState(0);
  const campoRef = useRef<HTMLInputElement>(null);
  // Escolher um resultado externo grava a obra no Clio antes de abrir a página dela.
  const [importando, setImportando] = useState<string | null>(null);
  const [erroImportacao, setErroImportacao] = useState<string | null>(null);

  /** Troca o filtro e devolve o foco ao campo, para as setas seguirem funcionando. */
  function filtrar(tipo: TipoObra | null) {
    setFiltro(tipo);
    campoRef.current?.focus();
  }

  const termoLimpo = termo.trim();
  const buscavel = termoLimpo.length >= 2;
  const chave = `${filtro ?? ""}|${termoLimpo}`;

  // Fase derivada: enquanto a resposta não for da consulta atual, está buscando.
  const estado: Estado = !buscavel
    ? { fase: "ocioso" }
    : respondida?.chave !== chave
      ? { fase: "buscando" }
      : respondida.busca
        ? { fase: "pronto", busca: respondida.busca }
        : { fase: "erro" };

  // Busca enquanto digita, com espera curta e cancelamento da requisição anterior.
  // Sem termo, uma chamada vazia traz só os acervos (para os filtros).
  useEffect(() => {
    const controle = new AbortController();
    const espera = setTimeout(
      async () => {
        const parametros = new URLSearchParams({ q: buscavel ? termoLimpo : "" });
        if (filtro) parametros.set("tipo", filtro);
        try {
          const resposta = await fetch(`/api/busca?${parametros}`, { signal: controle.signal });
          if (!resposta.ok) throw new Error(String(resposta.status));
          const dados = (await resposta.json()) as Resposta;
          setAcervos(dados.acervos);
          setRespondida({ chave, busca: dados.busca });
          setAtiva(0);
        } catch {
          if (!controle.signal.aborted) setRespondida({ chave, busca: null });
        }
      },
      buscavel ? ESPERA_DIGITACAO_MS : 0,
    );
    return () => {
      clearTimeout(espera);
      controle.abort();
    };
  }, [termoLimpo, buscavel, filtro, chave]);

  const obras = useMemo(
    () => (buscavel && respondida?.chave === chave && respondida.busca ? respondida.busca.obras : []),
    [buscavel, respondida, chave],
  );

  const externas = useMemo(
    () => (buscavel && respondida?.chave === chave && respondida.busca ? respondida.busca.externo.obras : []),
    [buscavel, respondida, chave],
  );

  // Resultados agrupados por acervo, na ordem da lista de acervos: os do Clio primeiro, depois os de fora.
  const grupos = useMemo(
    () =>
      acervos
        .map((acervo) => ({
          acervo,
          obras: obras.filter((o) => o.tipo === acervo.tipo),
          externas: externas.filter((o) => o.tipo === acervo.tipo),
        }))
        .filter((g) => g.obras.length + g.externas.length > 0),
    [acervos, obras, externas],
  );

  const opcoes: Opcao[] = useMemo(() => {
    if (!buscavel) return recentes.map((t, i) => ({ tipo: "recente", id: `${idBase}-r${i}`, termo: t }));
    const lista: Opcao[] = grupos.flatMap((g) => [
      ...g.obras.map((obra) => ({ tipo: "obra" as const, id: `${idBase}-o${obra.id}`, obra })),
      ...g.externas.map((obra) => ({ tipo: "externa" as const, id: idExterna(idBase, obra), obra })),
    ]);
    if (estado.fase === "pronto" || estado.fase === "erro") lista.push({ tipo: "cadastrar", id: `${idBase}-novo`, termo: termoLimpo });
    return lista;
  }, [buscavel, recentes, grupos, estado.fase, termoLimpo, idBase]);

  const indiceAtivo = Math.min(ativa, Math.max(opcoes.length - 1, 0));
  const opcaoAtiva = opcoes[indiceAtivo];

  useEffect(() => {
    if (opcaoAtiva) document.getElementById(opcaoAtiva.id)?.scrollIntoView({ block: "nearest" });
  }, [opcaoAtiva]);

  function lembrar(termoUsado: string) {
    const limpo = termoUsado.trim();
    if (limpo.length < 2) return;
    const atualizadas = [limpo, ...recentes.filter((t) => t.toLowerCase() !== limpo.toLowerCase())].slice(0, MAXIMO_RECENTES);
    setRecentes(atualizadas);
    gravarRecentes(atualizadas);
  }

  async function escolher(opcao: Opcao) {
    if (opcao.tipo === "recente") {
      setTermo(opcao.termo);
      return;
    }
    if (opcao.tipo === "externa") {
      if (importando) return;
      setImportando(opcao.id);
      setErroImportacao(null);
      const resultado = await importarObra(opcao.obra.fonte, opcao.obra.idExterno, crypto.randomUUID());
      setImportando(null);
      if (!resultado.ok) {
        setErroImportacao(resultado.mensagem);
        return;
      }
      lembrar(termoLimpo);
      fechar();
      router.push(`/obras/${resultado.obraId}`);
      return;
    }
    lembrar(termoLimpo);
    fechar();
    router.push(
      opcao.tipo === "obra"
        ? `/obras/${opcao.obra.id}`
        : `/obras/nova?${new URLSearchParams({ titulo: opcao.termo, ...(filtro ? { tipo: filtro } : {}) })}`,
    );
  }

  function aoTeclar(evento: EventoTeclado<HTMLInputElement>) {
    if (evento.key === "ArrowDown" || evento.key === "ArrowUp") {
      if (opcoes.length === 0) return;
      evento.preventDefault();
      const passo = evento.key === "ArrowDown" ? 1 : -1;
      setAtiva((indiceAtivo + passo + opcoes.length) % opcoes.length);
    } else if (evento.key === "Enter" && opcaoAtiva) {
      evento.preventDefault();
      escolher(opcaoAtiva);
    }
  }

  function limparRecentes() {
    setRecentes([]);
    gravarRecentes([]);
  }

  const totalObras = obras.length + externas.length;
  const anuncio =
    estado.fase === "buscando"
      ? "Buscando…"
      : importando
        ? "Trazendo a obra para o Clio…"
      : estado.fase === "erro"
        ? "Não foi possível buscar agora."
        : estado.fase === "pronto"
          ? totalObras === 0
            ? "Nenhuma obra encontrada."
            : `${totalObras} ${totalObras === 1 ? "obra encontrada" : "obras encontradas"}.`
          : "";

  const propsOpcao = (opcao: Opcao) => ({
    id: opcao.id,
    role: "option" as const,
    "aria-selected": opcao.id === opcaoAtiva?.id,
    onClick: () => escolher(opcao),
    onMouseMove: () => setAtiva(opcoes.indexOf(opcao)),
    className: cn(
      "flex cursor-pointer items-center gap-3 rounded-md px-3 py-2.5",
      opcao.id === opcaoAtiva?.id ? "bg-surface-raised" : "",
    ),
  });

  return (
    <>
      <div className="flex items-center gap-3 border-b border-border px-4">
        <Icones.buscar aria-hidden className="size-5 shrink-0 text-text-secondary" />
        <label htmlFor={`${idBase}-campo`} className="sr-only">
          Buscar obras
        </label>
        <input
          ref={campoRef}
          id={`${idBase}-campo`}
          type="search"
          role="combobox"
          aria-expanded={opcoes.length > 0}
          aria-controls={idLista}
          aria-autocomplete="list"
          aria-activedescendant={opcaoAtiva?.id}
          autoFocus
          autoComplete="off"
          spellCheck={false}
          maxLength={100}
          value={termo}
          onChange={(e) => setTermo(e.target.value)}
          onKeyDown={aoTeclar}
          placeholder="Buscar livros, filmes e séries"
          className="h-14 min-w-0 flex-1 bg-transparent text-base text-text outline-none placeholder:text-text-tertiary"
        />
        <button
          type="button"
          onClick={fechar}
          className="shrink-0 rounded-md px-2 py-1 text-sm text-text-secondary hover:text-text focus-visible:outline-2 focus-visible:outline-accent sm:hidden"
        >
          Fechar
        </button>
      </div>

      {acervos.length > 1 && (
        <div role="group" aria-label="Filtrar por acervo" className="flex gap-2 overflow-x-auto border-b border-border px-4 py-2.5">
          <Filtro ativo={filtro === null} onClick={() => filtrar(null)}>
            Tudo
          </Filtro>
          {acervos.map((a) => {
            const Icone = Icones[a.tipo];
            return (
              <Filtro key={a.tipo} ativo={filtro === a.tipo} onClick={() => filtrar(filtro === a.tipo ? null : a.tipo)}>
                <Icone aria-hidden className="size-3.5" />
                {a.nomeFuncional}
              </Filtro>
            );
          })}
        </div>
      )}

      <p className="sr-only" role="status" aria-live="polite">
        {anuncio}
      </p>

      <div className="min-h-0 flex-1 overflow-y-auto p-2" aria-busy={estado.fase === "buscando"}>
        <ul id={idLista} role="listbox" aria-label={buscavel ? "Resultados" : "Buscas recentes"} className="flex flex-col">
          {!buscavel && recentes.length > 0 && (
            <li role="presentation" className="flex items-center justify-between px-3 pt-2 pb-1">
              <span className="text-xs font-medium tracking-wide text-text-tertiary uppercase">Buscas recentes</span>
              <button
                type="button"
                onClick={limparRecentes}
                className="text-xs text-text-secondary hover:text-text focus-visible:outline-2 focus-visible:outline-accent"
              >
                Limpar
              </button>
            </li>
          )}
          {!buscavel &&
            opcoes.map(
              (opcao) =>
                opcao.tipo === "recente" && (
                  <li key={opcao.id} {...propsOpcao(opcao)}>
                    <Icones.buscar aria-hidden className="size-4 text-text-tertiary" />
                    <span className="text-sm text-text">{opcao.termo}</span>
                  </li>
                ),
            )}

          {buscavel &&
            grupos.map((grupo) => (
              <li key={grupo.acervo.tipo} role="presentation">
                <p role="presentation" className="px-3 pt-3 pb-1 text-xs font-medium tracking-wide text-text-tertiary uppercase">
                  {grupo.acervo.nomeTematico} · {grupo.acervo.nomeFuncional}
                </p>
                <ul role="group" aria-label={grupo.acervo.nomeFuncional}>
                  {grupo.obras.map((obra) => {
                    const opcao = opcoes.find((o) => o.tipo === "obra" && o.obra.id === obra.id)!;
                    const Icone = Icones[obra.tipo];
                    const detalhe = descreverResumo(obra);
                    return (
                      <li key={obra.id} {...propsOpcao(opcao)}>
                        {obra.capa ? (
                          <Capa imagem={obra.capa} tipo={obra.tipo} sizes="2rem" className="w-8 rounded-sm" />
                        ) : (
                          <Icone aria-hidden className="size-5 shrink-0 text-text-tertiary" strokeWidth={1.5} />
                        )}
                        <span className="flex min-w-0 flex-col">
                          <span className="truncate font-literaria text-lg leading-tight text-text">
                            {obra.titulo}
                            {obra.tituloOriginal && <span className="text-text-secondary"> ({obra.tituloOriginal})</span>}
                          </span>
                          {(detalhe || obra.statusValidacao === "pendente") && (
                            <span className="truncate text-xs text-text-secondary">
                              {detalhe}
                              {obra.statusValidacao === "pendente" && `${detalhe ? " · " : ""}só você vê (aguardando validação)`}
                            </span>
                          )}
                        </span>
                      </li>
                    );
                  })}
                  {grupo.externas.map((obra) => {
                    const opcao = opcoes.find((o) => o.tipo === "externa" && o.obra === obra)!;
                    const Icone = Icones[obra.tipo];
                    const detalhe = [obra.creditoPrincipal, formatarAno(obra.ano)].filter(Boolean).join(" · ");
                    const fonte = ROTULO_FONTE[obra.fonte] ?? obra.fonte;
                    const carregando = importando === opcao.id;
                    return (
                      <li key={opcao.id} {...propsOpcao(opcao)} aria-busy={carregando || undefined}>
                        {obra.capa ? (
                          <Capa imagem={obra.capa} tipo={obra.tipo} sizes="2rem" className="w-8 rounded-sm" />
                        ) : (
                          <Icone aria-hidden className="size-5 shrink-0 text-text-tertiary" strokeWidth={1.5} />
                        )}
                        <span className="flex min-w-0 flex-1 flex-col">
                          <span className="truncate font-literaria text-lg leading-tight text-text">
                            {obra.titulo}
                            {obra.tituloOriginal && obra.tituloOriginal !== obra.titulo && (
                              <span className="text-text-secondary"> ({obra.tituloOriginal})</span>
                            )}
                          </span>
                          <span className="truncate text-xs text-text-secondary">
                            {carregando ? "Trazendo para o Clio…" : detalhe}
                          </span>
                        </span>
                        <span className="shrink-0 rounded-full border border-border px-2 py-0.5 text-[0.6875rem] text-text-tertiary">
                          <span className="sr-only">do </span>
                          {fonte}
                        </span>
                      </li>
                    );
                  })}
                </ul>
              </li>
            ))}

          {buscavel && estado.fase === "pronto" && totalObras === 0 && (
            <li role="presentation" className="px-3 py-6 text-center text-sm text-text-secondary">
              Nenhuma obra encontrada para “{termoLimpo}”.
            </li>
          )}
          {buscavel && estado.fase === "erro" && (
            <li role="presentation" className="px-3 py-6 text-center text-sm text-danger">
              Não foi possível buscar agora. Tente de novo em instantes.
            </li>
          )}

          {opcoes.map(
            (opcao) =>
              opcao.tipo === "cadastrar" && (
                <li key={opcao.id} {...propsOpcao(opcao)} className={cn(propsOpcao(opcao).className, "mt-1")}>
                  <Icones.adicionar aria-hidden className="size-5 shrink-0 text-accent-text" />
                  <span className="text-sm text-text">
                    Cadastrar manualmente <span className="text-text-secondary">“{opcao.termo}”</span>
                  </span>
                </li>
              ),
          )}
        </ul>

        {!buscavel && recentes.length === 0 && (
          <p className="px-3 py-8 text-center text-sm text-text-secondary">Digite o título, o título original ou um autor.</p>
        )}
        {estado.fase === "buscando" && obras.length === 0 && (
          <p className="px-3 py-8 text-center text-sm text-text-secondary" aria-hidden>
            Buscando…
          </p>
        )}
        {erroImportacao && (
          <p role="alert" className="px-3 pt-2 pb-1 text-xs text-danger">
            {erroImportacao}
          </p>
        )}
        {estado.fase === "pronto" && estado.busca.externo.situacao === "indisponivel" && (
          <p className="px-3 pt-2 pb-1 text-xs text-text-tertiary">
            Os catálogos externos não responderam. Mostrando só o acervo do Clio.
          </p>
        )}
      </div>
    </>
  );
}

function Filtro({ ativo, onClick, children }: { ativo: boolean; onClick: () => void; children: ReactNode }) {
  return (
    <button
      type="button"
      aria-pressed={ativo}
      onClick={onClick}
      className={cn(
        "flex shrink-0 items-center gap-1.5 rounded-full border px-3 py-1 text-xs transition-colors focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent",
        ativo ? "border-accent bg-accent/15 text-text" : "border-border text-text-secondary hover:text-text",
      )}
    >
      {children}
    </button>
  );
}

/** Botão da busca: com rótulo e atalho na barra lateral, só ícone no header do mobile. */
export function BotaoBusca({ compacto = false }: { compacto?: boolean }) {
  const { abrir } = useBuscaGlobal();

  if (compacto) {
    return (
      <button
        type="button"
        onClick={abrir}
        aria-label="Buscar"
        className="flex size-10 items-center justify-center rounded-md text-text-secondary transition-colors hover:bg-surface-raised hover:text-text"
      >
        <Icones.buscar aria-hidden className="size-5" />
      </button>
    );
  }

  return (
    <button
      type="button"
      onClick={abrir}
      className="flex h-10 w-full items-center gap-3 rounded-md border border-border px-3 text-sm text-text-secondary transition-colors hover:bg-surface-raised hover:text-text"
    >
      <Icones.buscar aria-hidden className="size-4" />
      <span className="flex-1 text-left">Buscar</span>
      <kbd className="rounded border border-border px-1.5 font-sans text-xs text-text-tertiary">Ctrl K</kbd>
    </button>
  );
}

/** Id de DOM para um resultado externo ("filme/603" tem barra): só letras, dígitos e hífen. */
function idExterna(base: string, obra: ObraExterna) {
  return `${base}-e-${obra.fonte}-${obra.idExterno.replace(/[^a-zA-Z0-9]/g, "-")}`;
}
