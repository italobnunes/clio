import { srcSet, type Imagem } from "@/lib/imagens";
import { cn } from "@/lib/utils";

/** Avatar redondo; sem imagem, a inicial do nome. Decorativo: o nome está sempre ao lado. */
export function Avatar({
  nome,
  imagem,
  sizes,
  className,
}: {
  nome: string;
  imagem: Imagem | null;
  /** Largura em que aparece (ex.: "36px"), para escolher a variante. */
  sizes: string;
  className?: string;
}) {
  const base = "shrink-0 rounded-full border border-accent/50";
  if (imagem) {
    return (
      // eslint-disable-next-line @next/next/no-img-element
      <img src={imagem.url} srcSet={srcSet(imagem)} sizes={sizes} alt="" aria-hidden className={cn(base, "object-cover", className)} />
    );
  }
  return (
    <span aria-hidden className={cn(base, "flex items-center justify-center font-display text-accent-text", className)}>
      {nome.slice(0, 1).toUpperCase()}
    </span>
  );
}
