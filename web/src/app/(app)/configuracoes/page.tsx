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
