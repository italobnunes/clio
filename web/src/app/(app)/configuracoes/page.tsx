import type { Metadata } from "next";
import { Suspense } from "react";
import { CabecalhoPagina } from "@/components/cabecalho-pagina";
import { apiDaRequisicao } from "@/lib/api/client";
import { TEMA_PADRAO } from "@/lib/tema";
import { obterAcervos } from "@/lib/acervos";
import { EditorMetas } from "../perfil/editor-metas";
import { FormularioEmail, FormularioPerfil, FormularioSenha, LoginsVinculados, type OpcaoFuso } from "./conta";
import { ExcluirConta, ExportarDados, type ResumoExportacao } from "./dados";
import { SeletorSpoiler } from "./seletor-spoiler";
import { SeletorTema } from "./seletor-tema";

export const metadata: Metadata = { title: "Configurações" };

/** Configurações (docs/03 §2.9): perfil, conta, aparência, leitura, meta anual, seus dados e excluir conta. */
export default function PaginaConfiguracoes({ searchParams }: PageProps<"/configuracoes">) {
  return (
    <>
      <CabecalhoPagina titulo="Configurações" subtitulo="Preferências da sua conta" />
      <Suspense fallback={<Esqueleto altura="h-96" />}>
        <PerfilEConta />
      </Suspense>
      <section aria-labelledby="titulo-aparencia" className="flex flex-col gap-4 rounded-lg border border-border bg-surface p-5 sm:p-6">
        <h2 id="titulo-aparencia" className="wordmark text-base text-text">
          Aparência
        </h2>
        <Suspense fallback={<div className="h-24 animate-pulse rounded-md bg-surface-raised" aria-hidden />}>
          <TemaDaConta />
        </Suspense>
      </section>
      <section aria-labelledby="titulo-leitura" className="flex flex-col gap-4 rounded-lg border border-border bg-surface p-5 sm:p-6">
        <h2 id="titulo-leitura" className="wordmark text-base text-text">
          Leitura
        </h2>
        <Suspense fallback={<div className="h-24 animate-pulse rounded-md bg-surface-raised" aria-hidden />}>
          <SpoilerDaConta />
        </Suspense>
      </section>
      <Suspense fallback={<Esqueleto altura="h-40" />}>
        <MetaAnual />
      </Suspense>
      <Suspense fallback={<Esqueleto altura="h-64" />}>
        <SeusDados searchParams={searchParams} />
      </Suspense>
      <section id="creditos" aria-labelledby="titulo-creditos" className="flex scroll-mt-20 flex-col gap-3 rounded-lg border border-border bg-surface p-5 sm:p-6">
        <h2 id="titulo-creditos" className="wordmark text-base text-text">
          Sobre e créditos
        </h2>
        {/* Os termos do TMDB pedem o aviso abaixo, na seção de créditos, com o logo oficial (sem alterações). */}
        <a href="https://www.themoviedb.org/" target="_blank" rel="noreferrer" className="w-fit focus-visible:outline-2 focus-visible:outline-offset-4 focus-visible:outline-accent">
          {/* eslint-disable-next-line @next/next/no-img-element -- SVG estático e pequeno, sem otimização */}
          <img src="/creditos/tmdb.svg" alt="The Movie Database (TMDB)" width={110} height={14} className="h-3.5 w-auto" />
        </a>
        <p className="text-sm text-text-secondary">
          Dados e imagens de filmes e séries vêm do{" "}
          <a href="https://www.themoviedb.org/" className="text-accent-text underline-offset-4 hover:underline" target="_blank" rel="noreferrer">
            TMDB
          </a>
          .{" "}
          <span lang="en">This product uses TMDB and the TMDB APIs but is not endorsed, certified, or otherwise approved by TMDB.</span>
        </p>
        <p className="text-sm text-text-secondary">
          Dados e capas de livros vêm da{" "}
          <a href="https://openlibrary.org/" className="text-accent-text underline-offset-4 hover:underline" target="_blank" rel="noreferrer">
            Open Library
          </a>
          , do Internet Archive.
        </p>
      </section>
    </>
  );
}

async function SpoilerDaConta() {
  const api = await apiDaRequisicao();
  const { data } = await api.GET("/v1/eu/preferencias").catch(() => ({ data: undefined }));
  return <SeletorSpoiler modoAtual={data?.modoSpoiler ?? "auto_concluidas"} />;
}

async function TemaDaConta() {
  const api = await apiDaRequisicao();
  const { data } = await api.GET("/v1/eu/preferencias").catch(() => ({ data: undefined }));
  return <SeletorTema temaAtual={data?.tema ?? TEMA_PADRAO} />;
}

function Esqueleto({ altura }: { altura: string }) {
  return <div className={`${altura} animate-pulse rounded-lg bg-surface`} aria-hidden />;
}

function Secao({ id, titulo, children, perigo = false }: { id: string; titulo: string; children: React.ReactNode; perigo?: boolean }) {
  return (
    <section
      id={id}
      aria-labelledby={`titulo-${id}`}
      className={`flex scroll-mt-20 flex-col gap-4 rounded-lg border bg-surface p-5 sm:p-6 ${perigo ? "border-danger/50" : "border-border"}`}
    >
      <h2 id={`titulo-${id}`} className={`wordmark text-base ${perigo ? "text-danger" : "text-text"}`}>
        {titulo}
      </h2>
      {children}
    </section>
  );
}

function Subtitulo({ children }: { children: React.ReactNode }) {
  return <h3 className="text-sm font-medium text-text">{children}</h3>;
}

/** Fusos IANA com o deslocamento de agora (ex.: "America/Sao Paulo (UTC−3)"). Montado no servidor, para não divergir na hidratação. */
function opcoesDeFuso(atual: string): OpcaoFuso[] {
  const ids = [...Intl.supportedValuesOf("timeZone")];
  if (!ids.includes(atual)) ids.push(atual);
  const agora = new Date();
  return ids.sort().map((id) => {
    let deslocamento = "";
    try {
      const parte = new Intl.DateTimeFormat("en-US", { timeZone: id, timeZoneName: "shortOffset" })
        .formatToParts(agora)
        .find((p) => p.type === "timeZoneName")?.value;
      deslocamento = (parte ?? "").replace("GMT", "UTC").replace("-", "−") || "UTC";
    } catch {
      deslocamento = "";
    }
    return { id, rotulo: deslocamento ? `${id.replaceAll("_", " ")} (${deslocamento})` : id.replaceAll("_", " ") };
  });
}

async function obterConta() {
  const api = await apiDaRequisicao();
  const { data } = await api.GET("/v1/eu/conta").catch(() => ({ data: undefined }));
  return data;
}

function Indisponivel({ texto }: { texto: string }) {
  return <p className="rounded-lg border border-dashed border-border px-4 py-6 text-center text-sm text-text-secondary">{texto}</p>;
}

async function PerfilEConta() {
  const conta = await obterConta();
  if (!conta) return <Indisponivel texto="Não foi possível carregar sua conta agora." />;

  return (
    <>
      <Secao id="perfil" titulo="Perfil">
        <FormularioPerfil nome={conta.nomeExibicao} fuso={conta.fusoHorario} fusos={opcoesDeFuso(conta.fusoHorario)} />
      </Secao>
      <Secao id="conta" titulo="Conta">
        <div className="flex flex-col gap-3">
          <Subtitulo>E-mail</Subtitulo>
          <FormularioEmail email={conta.email} temSenha={conta.temSenha} />
        </div>
        <div className="flex flex-col gap-3 border-t border-border pt-4">
          <Subtitulo>Senha</Subtitulo>
          <FormularioSenha temSenha={conta.temSenha} />
        </div>
        <div className="flex flex-col gap-3 border-t border-border pt-4">
          <Subtitulo>Logins vinculados</Subtitulo>
          <LoginsVinculados
            logins={conta.logins}
            googleDisponivel={conta.googleDisponivel}
            googleClientId={process.env.NEXT_PUBLIC_GOOGLE_CLIENT_ID}
          />
        </div>
      </Secao>
    </>
  );
}

async function MetaAnual() {
  const api = await apiDaRequisicao();
  const [resposta, acervos] = await Promise.all([api.GET("/v1/clepsidra").catch(() => null), obterAcervos().catch(() => null)]);
  const clepsidra = resposta?.data;
  if (!clepsidra || !acervos) return <Indisponivel texto="Não foi possível carregar as metas agora." />;

  const ano = Number(clepsidra.anoAtual);
  return (
    <Secao id="meta-anual" titulo={`Meta anual · ${ano}`}>
      <p className="text-sm text-text-secondary">
        Quantos ciclos concluir no ano, por acervo. Cada meta é opcional; o andamento aparece na Clepsidra, no Perfil.
      </p>
      <EditorMetas
        ano={ano}
        acervos={clepsidra.acervos.map((t) => ({
          tipo: t.acervo,
          nome: acervos.find((a) => a.tipo === t.acervo)?.nomeTematico ?? t.acervo,
          meta: t.meta === null || t.meta === undefined ? null : Number(t.meta),
        }))}
        editavel
      />
    </Secao>
  );
}

function tamanhoLegivel(bytes: number) {
  if (bytes < 1024) return `${bytes} bytes`;
  const kb = bytes / 1024;
  if (kb < 1024) return `${Math.max(1, Math.round(kb))} KB`;
  return `${(kb / 1024).toLocaleString("pt-BR", { maximumFractionDigits: 1 })} MB`;
}

async function SeusDados({ searchParams }: Pick<PageProps<"/configuracoes">, "searchParams">) {
  const [conta, params, api] = await Promise.all([obterConta(), searchParams, apiDaRequisicao()]);
  if (!conta) return <Indisponivel texto="Não foi possível carregar seus dados agora." />;

  const { data } = await api.GET("/v1/eu/exportacoes/ultima").catch(() => ({ data: undefined }));
  const ultima = data ? resumoExportacao(data, conta.fusoHorario) : null;

  return (
    <>
      <Secao id="seus-dados" titulo="Seus dados">
        {params.exportacao === "indisponivel" && (
          <p role="alert" className="text-sm text-danger">
            Este arquivo não está mais disponível. Peça um novo abaixo.
          </p>
        )}
        <ExportarDados ultima={ultima} />
      </Secao>
      <Secao id="excluir-conta" titulo="Excluir conta" perigo>
        <ExcluirConta temSenha={conta.temSenha} email={conta.email} />
      </Secao>
    </>
  );
}

type Exportacao = { id: string; pronta: boolean; expiraEm?: string | null; tamanho?: number | string | null };

/** Datas no fuso da pessoa e tamanho em texto: tudo resolvido no servidor. */
function resumoExportacao(e: Exportacao, fuso: string): ResumoExportacao {
  const expira = e.expiraEm ? new Date(e.expiraEm) : null;
  return {
    id: e.id,
    pronta: e.pronta,
    expirada: expira !== null && expira.getTime() < Date.now(),
    expiraEm: expira ? new Intl.DateTimeFormat("pt-BR", { dateStyle: "long", timeStyle: "short", timeZone: fuso }).format(expira) : null,
    tamanho: e.tamanho === null || e.tamanho === undefined ? null : tamanhoLegivel(Number(e.tamanho)),
  };
}
