import type { Metadata } from "next";
import { Suspense } from "react";
import { EsqueletoFormulario, TituloConta } from "../moldura";
import { LinkIncompleto, parametrosDoLink } from "../moldura-link";
import { FormularioNovoEmail } from "./formulario";

export const metadata: Metadata = { title: "Confirmar novo e-mail", robots: { index: false } };

/** Conclui a troca de e-mail (Configurações → Conta). Como nos outros links, o token só é usado no clique. */
export default function PaginaConfirmarNovoEmail({ searchParams }: PageProps<"/confirmar-novo-email">) {
  return (
    <>
      <TituloConta titulo="Confirmar novo e-mail" subtitulo="Um clique e este passa a ser o e-mail da sua conta." />
      <Suspense fallback={<EsqueletoFormulario />}>
        <Conteudo searchParams={searchParams} />
      </Suspense>
    </>
  );
}

async function Conteudo({ searchParams }: Pick<PageProps<"/confirmar-novo-email">, "searchParams">) {
  const params = await searchParams;
  const link = parametrosDoLink(params);
  const email = typeof params.e === "string" ? params.e : "";
  return link && email ? <FormularioNovoEmail u={link.u} e={email} t={link.t} /> : <LinkIncompleto />;
}
