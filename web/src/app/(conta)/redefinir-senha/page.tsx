import type { Metadata } from "next";
import { Suspense } from "react";
import { FormularioRedefinirSenha } from "../formularios";
import { EsqueletoFormulario, TituloConta } from "../moldura";
import { LinkIncompleto, parametrosDoLink } from "../moldura-link";

export const metadata: Metadata = { title: "Nova senha", robots: { index: false } };

export default function PaginaRedefinirSenha({ searchParams }: PageProps<"/redefinir-senha">) {
  return (
    <>
      <TituloConta titulo="Nova senha" />
      <Suspense fallback={<EsqueletoFormulario />}>
        <Conteudo searchParams={searchParams} />
      </Suspense>
    </>
  );
}

async function Conteudo({ searchParams }: Pick<PageProps<"/redefinir-senha">, "searchParams">) {
  const link = parametrosDoLink(await searchParams);
  return link ? <FormularioRedefinirSenha u={link.u} t={link.t} /> : <LinkIncompleto />;
}
