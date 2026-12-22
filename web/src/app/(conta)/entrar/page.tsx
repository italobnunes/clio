import type { Metadata } from "next";
import Link from "next/link";
import { Suspense } from "react";
import { LimparAoAbrir } from "@/components/limpar-ao-abrir";
import { BotaoGoogle, FormularioEntrar } from "../formularios";
import { EsqueletoFormulario, Separador, TituloConta } from "../moldura";

export const metadata: Metadata = { title: "Entrar" };

const AVISOS: Record<string, string> = {
  "senha-redefinida": "Senha alterada. Entre com a nova senha.",
};

export default function PaginaEntrar({ searchParams }: PageProps<"/entrar">) {
  const googleClientId = process.env.NEXT_PUBLIC_GOOGLE_CLIENT_ID;

  return (
    <>
      <LimparAoAbrir />
      <TituloConta titulo="Bem-vindo de volta" subtitulo="Entre para continuar seus registros." />
      <Suspense fallback={<EsqueletoFormulario />}>
        <Formulario searchParams={searchParams} />
      </Suspense>
      {googleClientId && (
        <>
          <Separador>ou</Separador>
          <BotaoGoogle clientId={googleClientId} />
        </>
      )}
      <p className="mt-6 text-center text-sm text-text-secondary">
        Ainda não tem conta?{" "}
        <Link href="/cadastro" className="text-accent-text underline-offset-4 hover:underline">
          Criar conta
        </Link>
      </p>
    </>
  );
}

async function Formulario({ searchParams }: Pick<PageProps<"/entrar">, "searchParams">) {
  const { destino, aviso } = await searchParams;
  const textoAviso = typeof aviso === "string" ? AVISOS[aviso] : undefined;
  return (
    <FormularioEntrar
      destino={typeof destino === "string" ? destino : "/"}
      aviso={textoAviso ? { tipo: "sucesso", mensagem: textoAviso } : undefined}
    />
  );
}
