import type { Metadata } from "next";
import Link from "next/link";
import { Suspense } from "react";
import { CabecalhoPagina } from "@/components/cabecalho-pagina";
import { EstadoVazio } from "@/components/estado-vazio";
import { Button } from "@/components/ui/button";
import { LinhaObra } from "../_biblioteca/cartao";
import { listarBiblioteca } from "../_biblioteca/consulta";
import { BotaoBuscarObra } from "./botao-buscar";

export const metadata: Metadata = { title: "Registrar" };

/**
 * ＋ Registrar (docs/03 §1): buscar uma obra para adicionar (ou cadastrar à mão, quando
 * não está no catálogo), ou atualizar o progresso de algo em curso com um toque.
 */
export default function PaginaRegistrar() {
  return (
    <>
      <CabecalhoPagina titulo="Registrar" subtitulo="Adicionar uma obra ou atualizar o progresso" />
      <div className="flex flex-wrap items-center gap-3">
        <BotaoBuscarObra />
        <Button asChild variant="outline" size="lg">
          <Link href="/obras/nova">Cadastrar à mão</Link>
        </Button>
      </div>
      <Suspense fallback={<div aria-hidden className="h-40 animate-pulse rounded-md bg-surface-raised" />}>
        <EmCurso />
      </Suspense>
    </>
  );
}

async function EmCurso() {
  const pagina = await listarBiblioteca({ acervo: null, genero: null, ano: null, nota: null, consumo: null, favoritos: false, ordem: "recentes", pagina: 1 }, "em_curso", 20);
  if (pagina === null) {
    return (
      <EstadoVazio icone="erro" titulo="O acervo está fora do ar">
        Não foi possível carregar o que está em curso agora. Tente novamente em instantes.
      </EstadoVazio>
    );
  }

  if (pagina.itens.length === 0) {
    return (
      <EstadoVazio icone="anotar" titulo="Nada em curso">
        Quando você estiver lendo ou assistindo algo, o progresso pode ser atualizado daqui com um toque.
      </EstadoVazio>
    );
  }

  return (
    <section aria-labelledby="em-curso" className="flex flex-col gap-2">
      <h2 id="em-curso" className="wordmark text-base text-text">Em curso</h2>
      <ul className="flex flex-col rounded-md border border-border bg-surface px-4">
        {pagina.itens.map((item) => (
          <LinhaObra key={item.registroId} item={item} />
        ))}
      </ul>
      {pagina.temMais && (
        <Link
          href="/?status=em_curso"
          className="self-start rounded text-sm text-accent-text underline-offset-4 outline-none hover:underline focus-visible:ring-2 focus-visible:ring-accent/60"
        >
          Ver tudo na biblioteca
        </Link>
      )}
    </section>
  );
}
