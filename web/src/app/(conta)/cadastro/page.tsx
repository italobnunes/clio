import type { Metadata } from "next";
import Link from "next/link";
import { BotaoGoogle, FormularioCadastro } from "../formularios";
import { Separador, TituloConta } from "../moldura";

export const metadata: Metadata = { title: "Criar conta" };

export default function PaginaCadastro() {
  const googleClientId = process.env.NEXT_PUBLIC_GOOGLE_CLIENT_ID;

  return (
    <>
      <TituloConta titulo="Criar conta" subtitulo="Seu acervo pessoal de livros, filmes e séries." />
      <FormularioCadastro />
      {googleClientId && (
        <>
          <Separador>ou</Separador>
          <BotaoGoogle clientId={googleClientId} />
        </>
      )}
      <p className="mt-6 text-center text-sm text-text-secondary">
        Já tem conta?{" "}
        <Link href="/entrar" className="text-accent-text underline-offset-4 hover:underline">
          Entrar
        </Link>
      </p>
    </>
  );
}
