import type { Metadata } from "next";
import { Suspense } from "react";
import { CabecalhoPagina } from "@/components/cabecalho-pagina";
import { EstadoVazio } from "@/components/estado-vazio";
import { apiDaRequisicao } from "@/lib/api/client";
import type { TipoObra } from "@/lib/obras";
import { FormularioObra } from "./formulario-obra";

export const metadata: Metadata = { title: "Cadastrar obra" };

/**
 * Cadastro manual (docs/04 §6): o caminho obrigatório quando a obra não está no catálogo
 * ou a integração externa está fora. A busca em catálogo externo chega na 1.10.
 */
export default function PaginaNovaObra({ searchParams }: PageProps<"/obras/nova">) {
  return (
    <div className="mx-auto flex w-full max-w-3xl flex-col gap-8">
      <CabecalhoPagina titulo="Inscrever no acervo" subtitulo="Cadastrar uma obra à mão" />
      <Suspense fallback={<div className="h-96 animate-pulse rounded-lg bg-surface" aria-hidden />}>
        <Formulario searchParams={searchParams} />
      </Suspense>
    </div>
  );
}

async function Formulario({ searchParams }: Pick<PageProps<"/obras/nova">, "searchParams">) {
  const api = await apiDaRequisicao();
  const [status, generos, { tipo, titulo }] = await Promise.all([
    api.GET("/v1/status").catch(() => null),
    api.GET("/v1/generos").catch(() => null),
    searchParams,
  ]);

  const acervos = status?.data?.acervos;
  if (!acervos?.length || !generos?.data) {
    return (
      <EstadoVazio icone="erro" titulo="O acervo está fora do ar">
        Não foi possível carregar o formulário agora. Tente novamente em instantes.
      </EstadoVazio>
    );
  }

  const tipoInicial = acervos.find((a) => a.tipo === tipo)?.tipo ?? (acervos[0].tipo as TipoObra);
  return (
    <FormularioObra
      acervos={acervos}
      generos={generos.data}
      tipoInicial={tipoInicial}
      tituloInicial={typeof titulo === "string" ? titulo.slice(0, 300) : ""}
    />
  );
}
