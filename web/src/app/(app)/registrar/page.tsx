import type { Metadata } from "next";
import { CabecalhoPagina } from "@/components/cabecalho-pagina";
import { EstadoVazio } from "@/components/estado-vazio";
import { BotaoBuscarObra } from "./botao-buscar";

export const metadata: Metadata = { title: "Registrar" };

/**
 * ＋ Registrar (docs/03 §1): buscar uma obra para adicionar, ou atualizar o progresso
 * de algo em curso. A busca chega na 1.3 e o progresso rápido na 1.6.
 */
export default function PaginaRegistrar() {
  return (
    <>
      <CabecalhoPagina titulo="Registrar" subtitulo="Adicionar uma obra ou atualizar o progresso" />
      <div>
        <BotaoBuscarObra />
      </div>
      <EstadoVazio icone="anotar" titulo="Nada em curso">
        Quando você estiver lendo ou assistindo algo, o progresso pode ser atualizado daqui com um toque.
      </EstadoVazio>
    </>
  );
}
