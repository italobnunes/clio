import type { Metadata } from "next";
import { Suspense } from "react";
import { FormularioLinkDoEmail } from "../formularios";
import { EsqueletoFormulario, TituloConta } from "../moldura";
import { LinkIncompleto, parametrosDoLink } from "../moldura-link";

export const metadata: Metadata = { title: "Confirmar e-mail", robots: { index: false } };

/**
 * O token só é usado no clique: leitores de e-mail e antivírus costumam abrir links
 * sozinhos, o que gastaria um link de uso único se a confirmação fosse no GET.
 */
export default function PaginaConfirmarEmail({ searchParams }: PageProps<"/confirmar-email">) {
  return (
    <>
      <TituloConta titulo="Confirmar e-mail" subtitulo="Falta só um clique para ativar sua conta." />
      <Suspense fallback={<EsqueletoFormulario />}>
        <Conteudo searchParams={searchParams} />
      </Suspense>
    </>
  );
}

async function Conteudo({ searchParams }: Pick<PageProps<"/confirmar-email">, "searchParams">) {
  const link = parametrosDoLink(await searchParams);
  return link ? (
    <FormularioLinkDoEmail tipo="confirmacao" u={link.u} t={link.t} rotulo="Confirmar e entrar" />
  ) : (
    <LinkIncompleto />
  );
}
