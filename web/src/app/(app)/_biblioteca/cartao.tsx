import Link from "next/link";
import { Capa } from "@/components/capa";
import { Estrelas } from "@/components/estrelas";
import { Icones } from "@/components/icones";
import { cn } from "@/lib/utils";
import { descreverProgresso, formatarData, fracao, type ItemBiblioteca } from "@/lib/biblioteca";
import { formatarAno } from "@/lib/obras";
import { ProgressoRapido } from "./progresso-rapido";

/** Uma linha sobre onde a obra está, conforme a aba. */
function Situacao({ item }: { item: ItemBiblioteca }) {
  const p = item.progresso;
  switch (item.status) {
    case "em_curso":
    case "em_pausa": {
      const f = fracao(p);
      return (
        <div className="flex flex-col gap-1">
          <p className="text-xs text-text-secondary">{descreverProgresso(p)}</p>
          {f !== null && (
            <div aria-hidden className="h-1 overflow-hidden rounded-full bg-surface-raised">
              <div className="h-full rounded-full bg-accent" style={{ width: `${f * 100}%` }} />
            </div>
          )}
        </div>
      );
    }
    case "concluido":
      return (
        <p className="flex flex-wrap items-center gap-1.5 text-xs text-text-secondary">
          {p.emDia && <span className="rounded-full bg-accent/15 px-2 py-0.5 text-accent-text">Em dia</span>}
          {p.novidadeDisponivel && <span className="rounded-full border border-accent/60 px-2 py-0.5 text-accent-text">Episódio novo</span>}
          {item.fim ? `terminou em ${formatarData(item.fim)}` : "terminou"}
          {Number(item.ciclo) > 1 && ` · ${item.ciclo}ª vez`}
        </p>
      );
    case "abandonado":
      return <p className="text-xs text-text-secondary">{descreverProgresso(p)}</p>;
    default:
      return null;
  }
}

/** Atalho de progresso: no que está em curso, e na série em dia com episódio novo. */
function Atalho({ item }: { item: ItemBiblioteca }) {
  if (item.status === "em_curso" || item.status === "em_pausa") return <ProgressoRapido item={item} />;
  if (item.progresso.novidadeDisponivel) return <ProgressoRapido item={item} rotulo="Assistir o novo" />;
  return null;
}

/** Nota, selo Aclamado e lucerna: o que a pessoa marcou no ritual de encerramento. */
function Marcas({ item }: { item: ItemBiblioteca }) {
  const nota = item.nota === null ? null : Number(item.nota);
  if (nota === null && !item.favorito) return null;
  return (
    <p className="flex flex-wrap items-center gap-1.5 text-xs text-accent-text">
      {nota !== null && <Estrelas nota={nota} tamanho="size-3" />}
      {item.aclamado && <span className="sr-only">Aclamado</span>}
      {item.favorito && (
        <span className="inline-flex items-center gap-0.5">
          <Icones.favorito aria-hidden className="size-3.5" />
          <span className="sr-only">Favorita</span>
        </span>
      )}
    </p>
  );
}

function Credito({ item }: { item: ItemBiblioteca }) {
  const texto = [item.obra.creditoPrincipal, formatarAno(item.obra.ano)].filter(Boolean).join(" · ");
  return texto ? <p className="truncate text-xs text-text-tertiary">{texto}</p> : null;
}

/**
 * Cartão da grade. O título é o link (o cartão inteiro é clicável por um ::after), e o
 * atalho de progresso fica acima dele, para não abrir a página ao atualizar.
 */
export function CartaoObra({ item }: { item: ItemBiblioteca }) {
  return (
    <li className="group relative flex flex-col gap-2">
      <Capa imagem={item.obra.capa} tipo={item.obra.tipo} titulo={item.obra.titulo} sizes="(min-width: 1280px) 10rem, (min-width: 768px) 18vw, (min-width: 640px) 22vw, 31vw" className="w-full" />
      <div className="flex min-w-0 flex-col gap-1">
        <h3 className="line-clamp-2 text-sm font-medium text-text">
          <Link
            href={`/obras/${item.obra.id}`}
            className="rounded outline-none after:absolute after:inset-0 after:rounded-md group-hover:text-accent-text focus-visible:after:ring-2 focus-visible:after:ring-accent/60"
          >
            {item.obra.titulo}
          </Link>
        </h3>
        <Credito item={item} />
        <Marcas item={item} />
        <Situacao item={item} />
      </div>
      <div className="relative z-10 mt-auto empty:hidden">
        <Atalho item={item} />
      </div>
    </li>
  );
}

/** Linha da lista compacta. */
export function LinhaObra({ item, className }: { item: ItemBiblioteca; className?: string }) {
  return (
    <li className={cn("group relative flex items-center gap-3", className ?? "border-b border-border py-3 last:border-b-0")}>
      <Capa imagem={item.obra.capa} tipo={item.obra.tipo} sizes="2.5rem" className="w-10 p-0 [&_svg]:size-4" />
      <div className="flex min-w-0 flex-1 flex-col gap-1">
        <h3 className="truncate text-sm font-medium text-text">
          <Link
            href={`/obras/${item.obra.id}`}
            className="rounded outline-none after:absolute after:inset-0 group-hover:text-accent-text focus-visible:after:ring-2 focus-visible:after:ring-accent/60"
          >
            {item.obra.titulo}
          </Link>
        </h3>
        <Credito item={item} />
        <Marcas item={item} />
        <Situacao item={item} />
      </div>
      <div className="relative z-10 shrink-0 empty:hidden">
        <Atalho item={item} />
      </div>
    </li>
  );
}
