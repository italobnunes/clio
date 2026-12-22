import type { Metadata } from "next";
import Link from "next/link";
import { LimparAoAbrir } from "@/components/limpar-ao-abrir";
import { TituloConta } from "../moldura";

export const metadata: Metadata = { title: "Conta excluída", robots: { index: false } };

export default function PaginaContaExcluida() {
  return (
    <>
      <LimparAoAbrir fila />
      <TituloConta titulo="Conta excluída" subtitulo="Obrigado por ter passado por aqui." />
      <div className="flex flex-col gap-4 text-sm text-text-secondary">
        <p>
          Você saiu de todos os aparelhos. Seus dados estão sendo apagados agora, e um e-mail confirma quando terminar. Depois
          disso, não há como recuperá-los.
        </p>
        <Link href="/cadastro" className="text-center text-accent-text underline-offset-4 hover:underline">
          Criar uma conta nova
        </Link>
      </div>
    </>
  );
}
