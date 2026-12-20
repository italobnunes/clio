import type { Metadata } from "next";
import Link from "next/link";
import { FormularioReenviarConfirmacao } from "../formularios";
import { Separador, TituloConta } from "../moldura";

export const metadata: Metadata = { title: "Verifique seu e-mail" };

export default function PaginaVerifiqueSeuEmail() {
  return (
    <>
      <TituloConta
        titulo="Verifique seu e-mail"
        subtitulo="Enviamos um link de confirmação. Abra-o para ativar sua conta; ele vale por 3 horas."
      />
      <p className="text-sm text-text-secondary">
        Não chegou? Confira a caixa de spam ou peça um novo envio.
      </p>
      <Separador>reenviar</Separador>
      <FormularioReenviarConfirmacao />
      <p className="mt-6 text-center text-sm text-text-secondary">
        <Link href="/entrar" className="text-accent-text underline-offset-4 hover:underline">
          Voltar para a entrada
        </Link>
      </p>
    </>
  );
}
