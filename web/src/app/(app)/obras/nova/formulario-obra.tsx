"use client";

import Link from "next/link";
import { startTransition, useActionState, useEffect, useId, useRef, useState, type FormEvent, type ReactNode } from "react";
import { Capa } from "@/components/capa";
import { Aviso, CLASSE_ENTRADA } from "@/components/formulario";
import { Icones } from "@/components/icones";
import { SeletorImagem } from "@/components/seletor-imagem";
import { Button } from "@/components/ui/button";
import {
  ROTULO_PAPEL,
  ROTULO_SITUACAO,
  SITUACOES,
  descreverResumo,
  formatarAno,
  type Acervo,
  type Genero,
  type ObraResumo,
  type PapelCredito,
  type SituacaoPublicacao,
  type TipoObra,
} from "@/lib/obras";
import { cn } from "@/lib/utils";
import { cadastrarObra, type EstadoCadastroObra } from "./acoes";

type LinhaCredito = { chave: number; nome: string; papel: PapelCredito };
type LinhaTemporada = { chave: number; episodios: string; duracao: string };

let proximaChave = 1;
const novaChave = () => proximaChave++;

/** "" → null; número inteiro → número. */
function numero(texto: string): number | null {
  const limpo = texto.trim();
  if (!limpo) return null;
  const n = Number(limpo);
  return Number.isFinite(n) ? Math.trunc(n) : null;
}

/**
 * Cadastro manual de obra (docs/04 §6, entrega 1.2). Os campos mudam com o acervo,
 * que vem da lista aberta da API: um acervo novo aparece aqui sem mudar este código.
 */
export function FormularioObra({
  acervos,
  generos,
  tipoInicial,
  tituloInicial = "",
}: {
  acervos: Acervo[];
  generos: Genero[];
  tipoInicial: TipoObra;
  /** Vem da busca global ("Cadastrar manualmente “termo”"). */
  tituloInicial?: string;
}) {
  const [estado, enviar, pendente] = useActionState(cadastrarObra, {} as EstadoCadastroObra);

  // Envio sem <form action>: a action do React reinicia o formulário depois de cada envio,
  // e checkboxes controlados (a.C., gêneros) ficariam desmarcados na tela, mas não no estado.
  function aoEnviar(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    const submissor = (evento.nativeEvent as SubmitEvent).submitter;
    const formulario = new FormData(evento.currentTarget, submissor);
    startTransition(() => enviar(formulario));
  }

  const [tipo, setTipo] = useState<TipoObra>(tipoInicial);
  const acervo = acervos.find((a) => a.tipo === tipo) ?? acervos[0];

  const [titulo, setTitulo] = useState(tituloInicial);
  const [tituloOriginal, setTituloOriginal] = useState("");
  const [ano, setAno] = useState("");
  const [antesDeCristo, setAntesDeCristo] = useState(false);
  const [sinopse, setSinopse] = useState("");
  const [paginas, setPaginas] = useState("");
  const [isbn, setIsbn] = useState("");
  const [duracao, setDuracao] = useState("");
  const [situacao, setSituacao] = useState<SituacaoPublicacao | "">("");
  const [temporadas, setTemporadas] = useState<LinhaTemporada[]>(() => [{ chave: novaChave(), episodios: "", duracao: "" }]);
  const [creditos, setCreditos] = useState<LinhaCredito[]>(() => [
    { chave: novaChave(), nome: "", papel: acervo.papeisCredito[0] },
  ]);
  const [generosEscolhidos, setGenerosEscolhidos] = useState<string[]>([]);

  function trocarAcervo(novo: TipoObra) {
    setTipo(novo);
    const papeis = acervos.find((a) => a.tipo === novo)?.papeisCredito ?? [];
    // Papéis que não existem no novo acervo passam para o papel principal dele.
    setCreditos((atuais) => atuais.map((c) => (papeis.includes(c.papel) ? c : { ...c, papel: papeis[0] })));
  }

  const ehLivro = tipo === "livro";
  const ehFilme = tipo === "filme";
  const ehSerie = tipo === "serie";

  const anoNumero = numero(ano);
  const dados = {
    tipo,
    titulo,
    tituloOriginal: tituloOriginal || null,
    ano: anoNumero === null ? null : antesDeCristo ? -Math.abs(anoNumero) : anoNumero,
    sinopse: sinopse || null,
    totalPaginas: ehLivro ? numero(paginas) : null,
    isbn: ehLivro && isbn.trim() ? isbn : null,
    duracaoMin: ehFilme ? numero(duracao) : null,
    situacaoPublicacao: ehSerie && situacao ? situacao : null,
    temporadas: ehSerie
      ? temporadas.map((t, i) => ({
          numero: i + 1,
          totalEpisodios: numero(t.episodios) ?? 0,
          titulo: null,
          duracaoMediaEpisodioMin: numero(t.duracao),
        }))
      : null,
    creditos: creditos.filter((c) => c.nome.trim()).map((c) => ({ nome: c.nome, papel: c.papel })),
    generos: generosEscolhidos,
  };

  const erros = estado.campos ?? {};

  // Depois de um envio recusado, leva o foco ao primeiro campo com erro.
  const formularioRef = useRef<HTMLFormElement>(null);
  useEffect(() => {
    if (!estado.campos) return;
    formularioRef.current?.querySelector<HTMLElement>("[aria-invalid=true]")?.focus();
  }, [estado]);

  return (
    <form ref={formularioRef} onSubmit={aoEnviar} aria-busy={pendente} className="flex flex-col gap-8" noValidate>
      <input type="hidden" name="dados" value={JSON.stringify(dados)} />

      <fieldset className="flex flex-col gap-3">
        <legend className="mb-3 text-sm font-medium text-text">Acervo</legend>
        <div className="grid gap-3 sm:grid-cols-3">
          {acervos.map((a) => {
            const Icone = Icones[a.tipo];
            return (
              <label
                key={a.tipo}
                className="flex cursor-pointer items-center gap-3 rounded-lg border border-border bg-surface p-4 transition-colors hover:border-accent/60 has-checked:border-accent has-checked:bg-surface-raised has-focus-visible:ring-2 has-focus-visible:ring-accent/40"
              >
                <input
                  type="radio"
                  name="acervo"
                  value={a.tipo}
                  checked={tipo === a.tipo}
                  onChange={() => trocarAcervo(a.tipo)}
                  className="sr-only"
                />
                <Icone aria-hidden className="size-6 shrink-0 text-accent-text" strokeWidth={1.5} />
                <span className="flex flex-col">
                  <span className="font-literaria text-lg leading-tight text-text">{a.nomeTematico}</span>
                  <span className="text-xs text-text-secondary">{a.nomeFuncional}</span>
                </span>
              </label>
            );
          })}
        </div>
      </fieldset>

      <Secao titulo="Identificação">
        <Linha erros={erros.titulo} rotulo="Título" obrigatorio>
          {(p) => (
            <input
              {...p}
              value={titulo}
              onChange={(e) => setTitulo(e.target.value)}
              maxLength={300}
              autoComplete="off"
              className={CLASSE_ENTRADA}
            />
          )}
        </Linha>
        <Linha erros={erros.tituloOriginal} rotulo="Título original" dica="Se for diferente do título em português.">
          {(p) => (
            <input
              {...p}
              value={tituloOriginal}
              onChange={(e) => setTituloOriginal(e.target.value)}
              maxLength={300}
              autoComplete="off"
              className={CLASSE_ENTRADA}
            />
          )}
        </Linha>
        <div className="grid gap-4 sm:grid-cols-2">
          <Linha erros={erros.ano} rotulo={ehLivro ? "Ano de publicação" : "Ano de lançamento"}>
            {(p) => (
              <div className="flex items-center gap-3">
                <input
                  {...p}
                  type="number"
                  inputMode="numeric"
                  min={1}
                  value={ano}
                  onChange={(e) => setAno(e.target.value.replace("-", ""))}
                  className={cn(CLASSE_ENTRADA, "w-28")}
                />
                <label className="flex items-center gap-2 text-sm text-text-secondary">
                  <input
                    type="checkbox"
                    checked={antesDeCristo}
                    onChange={(e) => setAntesDeCristo(e.target.checked)}
                    className="size-4 accent-[var(--accent)]"
                  />
                  a.C.
                </label>
              </div>
            )}
          </Linha>
          {ehLivro && (
            <Linha erros={erros.totalPaginas} rotulo="Páginas" dica="Da edição que você tem ou conhece.">
              {(p) => (
                <input
                  {...p}
                  type="number"
                  inputMode="numeric"
                  min={1}
                  value={paginas}
                  onChange={(e) => setPaginas(e.target.value)}
                  className={cn(CLASSE_ENTRADA, "w-32")}
                />
              )}
            </Linha>
          )}
          {ehFilme && (
            <Linha erros={erros.duracaoMin} rotulo="Duração (minutos)">
              {(p) => (
                <input
                  {...p}
                  type="number"
                  inputMode="numeric"
                  min={1}
                  value={duracao}
                  onChange={(e) => setDuracao(e.target.value)}
                  className={cn(CLASSE_ENTRADA, "w-32")}
                />
              )}
            </Linha>
          )}
          {ehSerie && (
            <Linha erros={erros.situacaoPublicacao} rotulo="Situação" obrigatorio>
              {(p) => (
                <select
                  {...p}
                  value={situacao}
                  onChange={(e) => setSituacao(e.target.value as SituacaoPublicacao | "")}
                  className={CLASSE_ENTRADA}
                >
                  <option value="">Escolha…</option>
                  {SITUACOES.map((s) => (
                    <option key={s} value={s}>
                      {ROTULO_SITUACAO[s]}
                    </option>
                  ))}
                </select>
              )}
            </Linha>
          )}
        </div>
        {ehLivro && (
          <Linha erros={erros.isbn} rotulo="ISBN" dica="Opcional. ISBN-10 ou ISBN-13, com ou sem hífens.">
            {(p) => (
              <input
                {...p}
                value={isbn}
                onChange={(e) => setIsbn(e.target.value)}
                inputMode="numeric"
                autoComplete="off"
                maxLength={20}
                className={cn(CLASSE_ENTRADA, "sm:w-64")}
              />
            )}
          </Linha>
        )}
      </Secao>

      {ehSerie && (
        <Secao titulo="Temporadas" erros={erros.temporadas}>
          <ol className="flex flex-col gap-3">
            {temporadas.map((t, i) => (
              <li key={t.chave} className="flex flex-wrap items-end gap-3">
                <span className="w-24 pb-2.5 text-sm text-text-secondary">Temporada {i + 1}</span>
                <CampoCompacto rotulo="Episódios">
                  {(id) => (
                    <input
                      id={id}
                      type="number"
                      inputMode="numeric"
                      min={1}
                      value={t.episodios}
                      onChange={(e) =>
                        setTemporadas((ts) => ts.map((x) => (x.chave === t.chave ? { ...x, episodios: e.target.value } : x)))
                      }
                      className={cn(CLASSE_ENTRADA, "w-24")}
                    />
                  )}
                </CampoCompacto>
                <CampoCompacto rotulo="Min. por episódio">
                  {(id) => (
                    <input
                      id={id}
                      type="number"
                      inputMode="numeric"
                      min={1}
                      placeholder="opcional"
                      value={t.duracao}
                      onChange={(e) =>
                        setTemporadas((ts) => ts.map((x) => (x.chave === t.chave ? { ...x, duracao: e.target.value } : x)))
                      }
                      className={cn(CLASSE_ENTRADA, "w-28")}
                    />
                  )}
                </CampoCompacto>
                {temporadas.length > 1 && (
                  <Button
                    type="button"
                    variant="ghost"
                    size="icon"
                    aria-label={`Remover temporada ${i + 1}`}
                    onClick={() => setTemporadas((ts) => ts.filter((x) => x.chave !== t.chave))}
                  >
                    <Icones.remover aria-hidden />
                  </Button>
                )}
              </li>
            ))}
          </ol>
          <div>
            <Button
              type="button"
              variant="outline"
              size="sm"
              onClick={() => setTemporadas((ts) => [...ts, { chave: novaChave(), episodios: "", duracao: ts.at(-1)?.duracao ?? "" }])}
            >
              <Icones.adicionar aria-hidden />
              Adicionar temporada
            </Button>
          </div>
        </Secao>
      )}

      <Secao titulo="Pessoas" erros={erros.creditos}>
        <ul className="flex flex-col gap-3">
          {creditos.map((c, i) => (
            <li key={c.chave} className="flex flex-wrap items-end gap-3">
              <CampoCompacto rotulo="Nome" className="min-w-0 flex-1 basis-56">
                {(id) => (
                  <input
                    id={id}
                    value={c.nome}
                    autoComplete="off"
                    maxLength={200}
                    onChange={(e) => setCreditos((cs) => cs.map((x) => (x.chave === c.chave ? { ...x, nome: e.target.value } : x)))}
                    className={cn(CLASSE_ENTRADA, "w-full")}
                  />
                )}
              </CampoCompacto>
              <CampoCompacto rotulo="Papel">
                {(id) => (
                  <select
                    id={id}
                    value={c.papel}
                    onChange={(e) =>
                      setCreditos((cs) => cs.map((x) => (x.chave === c.chave ? { ...x, papel: e.target.value as PapelCredito } : x)))
                    }
                    className={CLASSE_ENTRADA}
                  >
                    {acervo.papeisCredito.map((papel) => (
                      <option key={papel} value={papel}>
                        {ROTULO_PAPEL[papel]}
                      </option>
                    ))}
                  </select>
                )}
              </CampoCompacto>
              <Button
                type="button"
                variant="ghost"
                size="icon"
                aria-label={c.nome.trim() ? `Remover ${c.nome.trim()}` : `Remover pessoa ${i + 1}`}
                onClick={() => setCreditos((cs) => cs.filter((x) => x.chave !== c.chave))}
              >
                <Icones.remover aria-hidden />
              </Button>
            </li>
          ))}
        </ul>
        <div>
          <Button
            type="button"
            variant="outline"
            size="sm"
            onClick={() => setCreditos((cs) => [...cs, { chave: novaChave(), nome: "", papel: acervo.papeisCredito[0] }])}
          >
            <Icones.adicionar aria-hidden />
            Adicionar pessoa
          </Button>
        </div>
      </Secao>

      <fieldset className="flex flex-col gap-3" aria-describedby={erros.generos ? "generos-erro" : undefined}>
        <legend className="wordmark mb-3 text-base text-text">Gêneros</legend>
        <div className="flex flex-wrap gap-2">
          {generos.map((g) => (
            <label
              key={g.slug}
              className="cursor-pointer rounded-full border border-border px-3 py-1.5 text-sm text-text-secondary transition-colors hover:border-accent/60 has-checked:border-accent has-checked:bg-accent/15 has-checked:text-text has-focus-visible:ring-2 has-focus-visible:ring-accent/40"
            >
              <input
                type="checkbox"
                className="sr-only"
                checked={generosEscolhidos.includes(g.slug)}
                onChange={(e) =>
                  setGenerosEscolhidos((gs) => (e.target.checked ? [...gs, g.slug] : gs.filter((x) => x !== g.slug)))
                }
              />
              {g.nome}
            </label>
          ))}
        </div>
        <Erros id="generos-erro" erros={erros.generos} />
      </fieldset>

      <Linha erros={erros.sinopse} rotulo="Sinopse">
        {(p) => (
          <textarea
            {...p}
            rows={4}
            maxLength={4000}
            value={sinopse}
            onChange={(e) => setSinopse(e.target.value)}
            className={cn(CLASSE_ENTRADA, "resize-y")}
          />
        )}
      </Linha>

      <CampoCapa />

      <ResultadoDuplicatas estado={estado} pendente={pendente} />
      {estado.mensagem && <Aviso estado={{ mensagem: estado.mensagem, tipo: "erro" }} />}

      <div className="flex flex-col gap-2 border-t border-border pt-6 sm:flex-row sm:items-center sm:justify-between">
        <p className="text-sm text-text-secondary">
          Obras cadastradas à mão ficam visíveis só para você até serem validadas.
        </p>
        <Button type="submit" size="lg" disabled={pendente}>
          {pendente ? "Cadastrando…" : "Cadastrar obra"}
        </Button>
      </div>
    </form>
  );
}

/** Avisos de obra já cadastrada (ISBN) ou parecida (título e ano), com o foco levado até eles. */
function ResultadoDuplicatas({ estado, pendente }: { estado: EstadoCadastroObra; pendente: boolean }) {
  const titulo = useRef<HTMLHeadingElement>(null);
  const temAviso = Boolean(estado.semelhantes?.length || estado.duplicada);

  useEffect(() => {
    if (temAviso) titulo.current?.focus();
  }, [estado.envio, temAviso]);

  if (estado.duplicada) {
    const [existente] = estado.duplicada.obras;
    return (
      <section className="flex flex-col gap-3 rounded-lg border border-danger/50 bg-surface p-5" aria-labelledby="titulo-duplicada">
        <h2 id="titulo-duplicada" ref={titulo} tabIndex={-1} className="font-literaria text-xl text-text outline-none">
          Esta obra já está no acervo
        </h2>
        {existente ? (
          <>
            <p className="text-sm text-text-secondary">O ISBN informado pertence a esta obra:</p>
            <ListaObras obras={[existente]} />
          </>
        ) : (
          <p className="text-sm text-text-secondary">
            O ISBN informado pertence a uma obra cadastrada por outra pessoa, que ainda aguarda validação. Confira o
            número ou cadastre sem o ISBN.
          </p>
        )}
      </section>
    );
  }

  if (!estado.semelhantes?.length) return null;

  return (
    <section className="flex flex-col gap-4 rounded-lg border border-accent/60 bg-surface p-5" aria-labelledby="titulo-semelhantes">
      <div className="flex flex-col gap-1">
        <h2 id="titulo-semelhantes" ref={titulo} tabIndex={-1} className="font-literaria text-xl text-text outline-none">
          Não seria uma destas?
        </h2>
        <p className="text-sm text-text-secondary">
          Já existe {estado.semelhantes.length === 1 ? "uma obra" : "obras"} com título e ano parecidos. Evite duplicar:
          se for a mesma, use a que já existe.
        </p>
      </div>
      <ListaObras obras={estado.semelhantes} />
      <div className="flex flex-col gap-2 sm:flex-row sm:items-center sm:justify-end">
        <Button type="submit" name="ignorarSemelhantes" value="sim" variant="outline" disabled={pendente}>
          Não é nenhuma destas: cadastrar
        </Button>
      </div>
    </section>
  );
}

function ListaObras({ obras }: { obras: ObraResumo[] }) {
  return (
    <ul className="flex flex-col divide-y divide-border rounded-md border border-border">
      {obras.map((o) => {
        const Icone = Icones[o.tipo];
        return (
          <li key={o.id}>
            <Link
              href={`/obras/${o.id}`}
              className="flex items-center gap-3 px-4 py-3 transition-colors hover:bg-surface-raised focus-visible:outline-2 focus-visible:outline-offset-[-2px] focus-visible:outline-accent"
            >
              {o.capa ? (
                <Capa imagem={o.capa} tipo={o.tipo} sizes="2.5rem" className="w-10 rounded-sm" />
              ) : (
                <Icone aria-hidden className="size-5 shrink-0 text-text-tertiary" strokeWidth={1.5} />
              )}
              <span className="flex min-w-0 flex-col">
                <span className="truncate font-literaria text-lg text-text">
                  {o.titulo}
                  {o.tituloOriginal && <span className="text-text-secondary"> ({o.tituloOriginal})</span>}
                </span>
                <span className="text-xs text-text-secondary">
                  {descreverResumo(o) || formatarAno(o.ano) || "Sem ano"}
                  {o.statusValidacao === "pendente" && " · aguardando validação"}
                </span>
              </span>
            </Link>
          </li>
        );
      })}
    </ul>
  );
}

function Secao({ titulo, erros, children }: { titulo: string; erros?: string[]; children: ReactNode }) {
  const id = useId();
  return (
    <section aria-labelledby={id} className="flex flex-col gap-4">
      <h2 id={id} className="wordmark text-base text-text">
        {titulo}
      </h2>
      {children}
      <Erros erros={erros} />
    </section>
  );
}

type PropsEntrada = { id: string; "aria-invalid"?: true; "aria-describedby"?: string; "aria-required"?: true };

/** Rótulo, dica e erros ligados ao campo por id (leitores de tela anunciam tudo junto). */
function Linha({
  rotulo,
  dica,
  erros,
  obrigatorio,
  children,
}: {
  rotulo: string;
  dica?: string;
  erros?: string[];
  obrigatorio?: boolean;
  children: (props: PropsEntrada) => ReactNode;
}) {
  const id = useId();
  const descritoPor = [erros ? `${id}-erro` : null, dica ? `${id}-dica` : null].filter(Boolean).join(" ") || undefined;
  return (
    <div className="flex flex-col gap-1.5">
      <label htmlFor={id} className="text-sm font-medium text-text">
        {rotulo}
        {obrigatorio && (
          <span className="text-text-secondary" aria-hidden>
            {" "}
            *
          </span>
        )}
      </label>
      {children({
        id,
        "aria-invalid": erros ? true : undefined,
        "aria-describedby": descritoPor,
        "aria-required": obrigatorio ? true : undefined,
      })}
      {dica && (
        <p id={`${id}-dica`} className="text-xs text-text-secondary">
          {dica}
        </p>
      )}
      <Erros id={`${id}-erro`} erros={erros} />
    </div>
  );
}

function CampoCompacto({
  rotulo,
  className,
  children,
}: {
  rotulo: string;
  className?: string;
  children: (id: string) => ReactNode;
}) {
  const id = useId();
  return (
    <div className={cn("flex flex-col gap-1", className)}>
      <label htmlFor={id} className="text-xs text-text-secondary">
        {rotulo}
      </label>
      {children(id)}
    </div>
  );
}

function Erros({ id, erros }: { id?: string; erros?: string[] }) {
  if (!erros?.length) return null;
  return (
    <p id={id} className="text-sm text-danger">
      {erros.join(" ")}
    </p>
  );
}

/**
 * Capa opcional: a imagem sobe para o armazenamento assim que escolhida, e o cadastro leva
 * só o ID do envio. A API confere a imagem e gera os tamanhos ao confirmar, depois de criar a obra.
 */
function CampoCapa() {
  const [capa, setCapa] = useState<{ envioId: string; previa: string } | null>(null);

  useEffect(() => {
    const previa = capa?.previa;
    return () => {
      if (previa) URL.revokeObjectURL(previa);
    };
  }, [capa]);

  return (
    <fieldset className="flex flex-col gap-3">
      <legend className="mb-1.5 text-sm font-medium text-text">
        Capa <span className="font-normal text-text-secondary">(opcional)</span>
      </legend>
      <div className="flex items-start gap-4">
        <div aria-hidden className="aspect-[2/3] w-20 shrink-0 overflow-hidden rounded-md border border-border bg-surface">
          {capa && (
            // Prévia local do arquivo escolhido (blob:), antes de existir qualquer variante.
            // eslint-disable-next-line @next/next/no-img-element
            <img src={capa.previa} alt="" className="size-full object-cover" />
          )}
        </div>
        <SeletorImagem
          rotulo="capa"
          temImagem={capa !== null}
          onEnviado={async (envioId, arquivo) => {
            setCapa({ envioId, previa: URL.createObjectURL(arquivo) });
            return null;
          }}
          onRemover={async () => {
            setCapa(null);
            return null;
          }}
          rotuloRemover="Tirar capa"
          dica="JPEG, PNG ou WebP, até 5 MB. A capa é recortada em 2:3, pelo centro."
        />
      </div>
      <input type="hidden" name="capaEnvioId" value={capa?.envioId ?? ""} />
    </fieldset>
  );
}
