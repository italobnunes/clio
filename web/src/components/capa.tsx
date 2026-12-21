import { Icones } from "@/components/icones";
import { srcSet, type Imagem } from "@/lib/imagens";
import type { TipoObra } from "@/lib/obras";
import { cn } from "@/lib/utils";

/**
 * Capa da obra em 2:3. Com imagem, o navegador escolhe a variante pelo `sizes` (a largura em
 * que a capa aparece). Sem imagem, o medalhão do acervo, com o título se couber.
 * É decorativa: o título está sempre ao lado, em texto.
 */
export function Capa({
  imagem,
  tipo,
  titulo,
  sizes,
  prioridade = false,
  className,
}: {
  imagem: Imagem | null;
  tipo: TipoObra;
  /** Mostrado sobre o medalhão quando não há imagem. */
  titulo?: string;
  sizes: string;
  /** A capa principal da página: carrega logo, sem esperar a rolagem. */
  prioridade?: boolean;
  className?: string;
}) {
  const base = "aspect-[2/3] shrink-0 overflow-hidden rounded-md border border-border bg-surface";
  if (imagem) {
    return (
      // As variantes já vêm no tamanho certo do armazenamento: o otimizador do Next não acrescenta nada.
      // eslint-disable-next-line @next/next/no-img-element
      <img
        src={imagem.url}
        srcSet={srcSet(imagem)}
        sizes={sizes}
        alt=""
        aria-hidden
        loading={prioridade ? "eager" : "lazy"}
        fetchPriority={prioridade ? "high" : undefined}
        decoding="async"
        className={cn(base, "object-cover", className)}
      />
    );
  }

  const Icone = Icones[tipo];
  return (
    <div aria-hidden className={cn(base, "flex flex-col items-center justify-center gap-2 p-2 text-center", className)}>
      <Icone className="size-[min(3rem,40%)] text-accent-text/80" strokeWidth={1.25} />
      {titulo && <span className="line-clamp-3 font-literaria text-sm leading-tight text-text-secondary">{titulo}</span>}
    </div>
  );
}
