import type { Metadata } from "next";
import Link from "next/link";
import { CabecalhoPagina } from "@/components/cabecalho-pagina";
import { EstadoVazio } from "@/components/estado-vazio";
import { Button } from "@/components/ui/button";

export const metadata: Metadata = { title: "Museion" };

/** Museion, o catálogo (docs/03 §2.3). Os trilhos da fase 1 chegam na entrega 1.13. */
export default function PaginaCatalogo() {
  return (
    <>
      <CabecalhoPagina titulo="Museion" subtitulo="Descobrir obras" />
      <EstadoVazio
        icone="catalogo"
        titulo="Nada para continuar por enquanto"
        acao={
          <Button asChild variant="outline">
            <Link href="/registrar">Registrar uma obra</Link>
          </Button>
        }
      >
        As obras que você estiver lendo ou assistindo aparecem aqui, prontas para retomar de onde parou.
      </EstadoVazio>
    </>
  );
}
