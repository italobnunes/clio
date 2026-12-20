import type { Metadata } from "next";
import { Suspense } from "react";
import { FormularioLinkDoEmail } from "../../formularios";
import { EsqueletoFormulario, TituloConta } from "../../moldura";
import { LinkIncompleto, parametrosDoLink } from "../../moldura-link";

export const metadata: Metadata = { title: "Entrar com link", robots: { index: false } };

/** Como na confirmação: o link de uso único só é gasto no clique. */
export default function PaginaEntrarComLink({ searchParams }: PageProps<"/entrar/link">) {
  return (
    <>
      <TituloConta titulo="Entrar com link" subtitulo="Confirme para abrir sua sessão neste navegador." />
      <Suspense fallback={<EsqueletoFormulario />}>
        <Conteudo searchParams={searchParams} />
      </Suspense>
    </>
  );
}

async function Conteudo({ searchParams }: Pick<PageProps<"/entrar/link">, "searchParams">) {
  const link = parametrosDoLink(await searchParams);
  return link ? <FormularioLinkDoEmail tipo="acesso" u={link.u} t={link.t} rotulo="Entrar no Clio" /> : <LinkIncompleto />;
}
