import type { Metadata } from "next";
import { Suspense } from "react";
import { CabecalhoPagina } from "@/components/cabecalho-pagina";
import { apiDaRequisicao } from "@/lib/api/client";
import { TEMA_PADRAO } from "@/lib/tema";
import { SeletorSpoiler } from "./seletor-spoiler";
import { SeletorTema } from "./seletor-tema";

export const metadata: Metadata = { title: "Configurações" };

/** Configurações (docs/03 §2.9). As demais seções chegam com a entrega 1.12. */
export default function PaginaConfiguracoes() {
  return (
    <>
      <CabecalhoPagina titulo="Configurações" subtitulo="Preferências da sua conta" />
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
