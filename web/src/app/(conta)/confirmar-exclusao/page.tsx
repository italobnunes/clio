import type { Metadata } from "next";
import { Suspense } from "react";
import { EsqueletoFormulario, TituloConta } from "../moldura";
import { LinkIncompleto, parametrosDoLink } from "../moldura-link";
import { FormularioConfirmarExclusao } from "./formulario";

export const metadata: Metadata = { title: "Confirmar exclusão da conta", robots: { index: false } };

/** Conclui a exclusão pedida sem senha (Configurações → Excluir conta). O token só é usado no clique. */
export default function PaginaConfirmarExclusao({ searchParams }: PageProps<"/confirmar-exclusao">) {
  return (
    <>
      <TituloConta titulo="Excluir sua conta" subtitulo="Este é o último passo. Não dá para desfazer." />
      <Suspense fallback={<EsqueletoFormulario />}>
        <Conteudo searchParams={searchParams} />
      </Suspense>
    </>
  );
}

async function Conteudo({ searchParams }: Pick<PageProps<"/confirmar-exclusao">, "searchParams">) {
  const link = parametrosDoLink(await searchParams);
  return link ? <FormularioConfirmarExclusao u={link.u} t={link.t} /> : <LinkIncompleto />;
}
