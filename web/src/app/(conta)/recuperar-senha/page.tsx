import type { Metadata } from "next";
import Link from "next/link";
import { FormularioRecuperarSenha } from "../formularios";
import { TituloConta } from "../moldura";

export const metadata: Metadata = { title: "Recuperar senha" };

export default function PaginaRecuperarSenha() {
  return (
    <>
      <TituloConta
        titulo="Recuperar senha"
        subtitulo="Informe o e-mail da sua conta e enviaremos um link para criar uma nova senha."
      />
      <FormularioRecuperarSenha />
      <p className="mt-6 text-center text-sm text-text-secondary">
        <Link href="/entrar" className="text-accent-text underline-offset-4 hover:underline">
          Voltar para a entrada
        </Link>
      </p>
    </>
  );
}
