import type { Metadata } from "next";
import Link from "next/link";
import { Suspense } from "react";
import { CabecalhoPagina } from "@/components/cabecalho-pagina";
import { EstadoVazio } from "@/components/estado-vazio";
import { Icones } from "@/components/icones";
import { Button } from "@/components/ui/button";
import { obterAcervos } from "@/lib/acervos";
import { apiDaRequisicao } from "@/lib/api/client";
import type { Acervo, TipoObra } from "@/lib/obras";
import { hrefPergaminho } from "@/lib/tempo";
import { cn } from "@/lib/utils";
import { AnoPergaminho } from "./ano";
import { MaisAnos } from "./mais-anos";

export const metadata: Metadata = { title: "Pergaminho do Tempo" };

/**
 * Pergaminho do Tempo (docs/03 §2.2): os ciclos concluídos numa faixa vertical, do mais recente
 * ao mais antigo, um ano por vez. Releituras aparecem de novo, cada uma na sua data.
 */
export default function PaginaPergaminho({ searchParams }: PageProps<"/pergaminho">) {
  return (
    <>
      <CabecalhoPagina titulo="Pergaminho do Tempo" subtitulo="O que você concluiu, ano a ano" />
      <Suspense fallback={<div aria-hidden className="h-96 animate-pulse rounded-lg bg-surface" />}>
        <Conteudo searchParams={searchParams} />
      </Suspense>
    </>
  );
}

async function Conteudo({ searchParams }: Pick<PageProps<"/pergaminho">, "searchParams">) {
  const busca = await searchParams;
  const acervos = await obterAcervos().catch(() => null);
  if (acervos === null) return <ForaDoAr />;

  const pedido = typeof busca.acervo === "string" ? busca.acervo : null;
  const acervo = acervos.some((a) => a.tipo === pedido) ? (pedido as TipoObra) : null;
  const anoPedido = Number(busca.ano);
  const ano = Number.isInteger(anoPedido) && anoPedido >= 1900 && anoPedido <= 9999 ? anoPedido : undefined;

  const api = await apiDaRequisicao();
  const resposta = await api
    .GET("/v1/pergaminho", { params: { query: { ano, acervo: acervo ?? undefined } } })
    .catch(() => null);
  const pergaminho = resposta?.data;
  if (!pergaminho) return <ForaDoAr />;

  const anos = pergaminho.anos.map(Number);
  const atual = Number(pergaminho.ano);
  const nomeAcervo = acervos.find((a) => a.tipo === acervo)?.nomeTematico;

  return (
    <div className="flex flex-col gap-6">
      <div className="flex flex-wrap items-center gap-3">
        <SeletorAcervo acervos={acervos} acervo={acervo} />
        <Button asChild variant="ghost" size="sm" className="ml-auto">
          <Link href={acervo ? `/?acervo=${acervo}&status=concluido` : "/?status=concluido"}>
            <Icones.biblioteca aria-hidden />
            Ver na biblioteca
          </Link>
        </Button>
      </div>

      {anos.length === 0 ? (
        <EstadoVazio
          icone="pergaminho"
          titulo={nomeAcervo ? `Nada concluído em ${nomeAcervo} ainda` : "O pergaminho ainda está em branco"}
        >
          Cada obra que você concluir ganha uma linha aqui, no ano e no mês em que terminou. Releituras aparecem de novo.
        </EstadoVazio>
      ) : (
        <>
          {anos.length > 1 && <SaltoAno anos={anos} atual={atual} acervo={acervo} />}
          {/* A faixa do pergaminho: fundo próprio (timeline-band) com filete dourado nas laterais. */}
          <div className="relative mx-auto flex w-full max-w-2xl flex-col gap-10 rounded-lg border-x-2 border-accent/60 bg-timeline-band px-3 py-8 shadow-sm sm:px-8">
            <AnoPergaminho ano={atual} entradas={pergaminho.entradas} />
            <MaisAnos key={`${acervo ?? "todos"}-${atual}`} anos={anos.filter((a) => a < atual)} acervo={acervo} />
          </div>
        </>
      )}
    </div>
  );
}

const CLASSE_PILULA =
  "flex shrink-0 items-center gap-2 rounded-full border px-3 py-1.5 text-sm whitespace-nowrap outline-none focus-visible:ring-2 focus-visible:ring-accent/60";

function SeletorAcervo({ acervos, acervo }: { acervos: Acervo[]; acervo: TipoObra | null }) {
  const opcoes = [{ tipo: null, rotulo: "Todos" }, ...acervos.map((a) => ({ tipo: a.tipo, rotulo: a.nomeTematico }))];
  return (
    <nav aria-label="Acervo" className="-mx-1 overflow-x-auto px-1 py-0.5 [scrollbar-width:none]">
      <ul className="flex w-max gap-2">
        {opcoes.map((o) => {
          const ativo = acervo === o.tipo;
          const Icone = o.tipo ? Icones[o.tipo] : Icones.biblioteca;
          return (
            <li key={o.tipo ?? "todos"}>
              <Link
                href={hrefPergaminho(o.tipo)}
                aria-current={ativo ? "page" : undefined}
                className={cn(CLASSE_PILULA, ativo ? "border-accent bg-accent/10 text-accent-text" : "border-border text-text-secondary hover:text-text")}
              >
                <Icone aria-hidden className="size-4" strokeWidth={1.5} />
                {o.rotulo}
              </Link>
            </li>
          );
        })}
      </ul>
    </nav>
  );
}

/** Ir direto para um ano: os anos com conclusões, do mais recente ao mais antigo. */
function SaltoAno({ anos, atual, acervo }: { anos: number[]; atual: number; acervo: TipoObra | null }) {
  return (
    <nav aria-label="Anos" className="-mx-1 overflow-x-auto px-1 py-0.5 [scrollbar-width:none]">
      <ul className="mx-auto flex w-max gap-1">
        {anos.map((a) => (
          <li key={a}>
            <Link
              href={hrefPergaminho(acervo, a)}
              aria-current={a === atual ? "page" : undefined}
              className={cn(
                "block rounded px-2.5 py-1 text-sm tabular-nums outline-none focus-visible:ring-2 focus-visible:ring-accent/60",
                a === atual ? "bg-surface-raised text-accent-text" : "text-text-secondary hover:text-text",
              )}
            >
              {a}
            </Link>
          </li>
        ))}
      </ul>
    </nav>
  );
}

function ForaDoAr() {
  return (
    <EstadoVazio icone="erro" titulo="O pergaminho está fora do alcance">
      Não foi possível carregar o seu histórico agora. Tente novamente em instantes.
    </EstadoVazio>
  );
}
