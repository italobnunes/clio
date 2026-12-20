import type { Metadata } from "next";
import Link from "next/link";
import { CabecalhoPagina } from "@/components/cabecalho-pagina";
import { EstadoVazio } from "@/components/estado-vazio";
import { Button } from "@/components/ui/button";

export const metadata: Metadata = { title: "Biblioteca de Alexandria" };

/** Biblioteca de Alexandria (docs/03 §2.1). O acervo de verdade chega na entrega 1.6. */
export default function PaginaBiblioteca() {
  return (
    <>
      <CabecalhoPagina titulo="Biblioteca de Alexandria" subtitulo="Seu acervo" />
      <EstadoVazio
        icone="biblioteca"
        titulo="Seu acervo ainda está vazio"
        acao={
          <Button asChild>
            <Link href="/registrar">Registrar uma obra</Link>
          </Button>
        }
      >
        Comece pelo livro, filme ou série que está lendo ou assistindo agora, ou por um que marcou você.
      </EstadoVazio>
    </>
  );
}
