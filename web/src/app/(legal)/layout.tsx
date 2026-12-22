import Link from "next/link";
import { LEGAL, RASCUNHO, dataPorExtenso } from "@/lib/legal";

/** Termos e privacidade: texto longo, legível sem conta, fora da navegação do app. */
export default function LayoutLegal({ children }: { children: React.ReactNode }) {
  return (
    <main className="mx-auto flex w-full max-w-2xl flex-1 flex-col px-5 py-10 sm:py-16">
      <Link href="/" className="wordmark mb-10 self-center text-3xl text-accent-text" aria-label="Clio, página inicial">
        Clio
      </Link>
      {RASCUNHO && (
        <p role="note" className="mb-8 rounded-md border border-accent/50 px-4 py-3 text-sm text-text-secondary">
          Rascunho em revisão: falta informar quem responde pelo Clio e o contato. O texto pode mudar antes do beta.
        </p>
      )}
      <article className="texto-legal">{children}</article>
      <footer className="mt-12 flex flex-wrap justify-between gap-3 border-t border-border pt-6 text-sm text-text-secondary">
        <span>Versão de {dataPorExtenso(LEGAL.versao)}</span>
        <nav aria-label="Documentos" className="flex gap-4">
          <Link href="/termos" className="hover:text-text">Termos de uso</Link>
          <Link href="/privacidade" className="hover:text-text">Privacidade</Link>
        </nav>
      </footer>
    </main>
  );
}
