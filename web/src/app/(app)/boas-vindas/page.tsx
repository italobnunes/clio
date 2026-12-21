import type { Metadata } from "next";
import Link from "next/link";
import { Suspense, type ReactNode } from "react";
import { Button } from "@/components/ui/button";
import { obterAcervos } from "@/lib/acervos";
import { apiDaRequisicao } from "@/lib/api/client";
import { TEMA_PADRAO } from "@/lib/tema";
import { cn } from "@/lib/utils";
import { SeletorTema } from "../configuracoes/seletor-tema";
import { EditorMetas } from "../perfil/editor-metas";
import { concluirOnboarding } from "./acoes";
import { AdicionarObras } from "./adicionar-obras";

export const metadata: Metadata = { title: "Boas-vindas" };

const PASSOS = [
  { id: "obras", titulo: "Obras que marcaram você", subtitulo: "Cinco livros, filmes ou séries de que você não esquece. Eles abrem a sua biblioteca." },
  { id: "meta", titulo: "Meta anual", subtitulo: "Quantos ciclos concluir este ano, por acervo. É opcional e dá para mudar depois." },
  { id: "tema", titulo: "Tema", subtitulo: "Escuro, claro ou o do seu dispositivo. Também fica nas Configurações." },
] as const;

type IdPasso = (typeof PASSOS)[number]["id"];

/**
 * Onboarding (docs/03 §2.10, entrega 1.13): obras marcantes, meta anual e tema. A conta nova
 * chega aqui uma vez, vinda da biblioteca vazia; qualquer passo pode ser pulado. O passo fica
 * na URL, para o voltar do navegador funcionar. A importação de outros apps é da fase 2.
 */
export default function PaginaBoasVindas({ searchParams }: PageProps<"/boas-vindas">) {
  return (
    <Suspense fallback={<div aria-hidden className="h-96 animate-pulse rounded-md bg-surface-raised" />}>
      <Conteudo searchParams={searchParams} />
    </Suspense>
  );
}

async function Conteudo({ searchParams }: Pick<PageProps<"/boas-vindas">, "searchParams">) {
  const { passo } = await searchParams;
  const indice = Math.max(0, PASSOS.findIndex((p) => p.id === passo));
  const atual = PASSOS[indice];
  const proximo = PASSOS[indice + 1];

  return (
    <div className="mx-auto flex w-full max-w-2xl flex-col gap-8">
      <header className="flex flex-col gap-4">
        <div className="flex items-start justify-between gap-4">
          <div className="flex flex-col gap-1">
            <p className="text-sm text-accent-text">Boas-vindas ao Clio</p>
            <h1 className="font-literaria text-3xl text-text">{atual.titulo}</h1>
          </div>
          <form action={concluirOnboarding}>
            <Button type="submit" variant="ghost" size="sm" className="shrink-0 text-text-secondary">
              Pular tudo
            </Button>
          </form>
        </div>
        <p className="text-sm text-text-secondary">{atual.subtitulo}</p>
        <ol aria-label="Passos" className="flex gap-2">
          {PASSOS.map((p, i) => (
            <li key={p.id} className="flex flex-1 flex-col gap-1">
              <span aria-hidden className={cn("h-1 rounded-full", i <= indice ? "bg-accent" : "bg-surface-raised")} />
              <span className={cn("text-xs", i === indice ? "text-text" : "text-text-tertiary")} aria-current={i === indice ? "step" : undefined}>
                <span className="sr-only">Passo {i + 1} de {PASSOS.length}: </span>
                {p.titulo}
              </span>
            </li>
          ))}
        </ol>
      </header>

      <Passo id={atual.id} />

      <footer className="flex items-center justify-between gap-3 border-t border-border pt-4">
        {indice > 0 ? (
          <Button asChild variant="ghost">
            <Link href={`/boas-vindas?passo=${PASSOS[indice - 1].id}`}>Voltar</Link>
          </Button>
        ) : (
          <span />
        )}
        {proximo ? (
          <Button asChild>
            <Link href={`/boas-vindas?passo=${proximo.id}`}>Continuar</Link>
          </Button>
        ) : (
          <form action={concluirOnboarding}>
            <Button type="submit">Abrir minha biblioteca</Button>
          </form>
        )}
      </footer>
    </div>
  );
}

function Passo({ id }: { id: IdPasso }): ReactNode {
  switch (id) {
    case "obras":
      return <AdicionarObras />;
    case "meta":
      return <PassoMeta />;
    case "tema":
      return <PassoTema />;
  }
}

function Indisponivel({ texto }: { texto: string }) {
  return <p className="rounded-md border border-dashed border-border px-4 py-6 text-center text-sm text-text-secondary">{texto} Você pode seguir e ajustar depois nas Configurações.</p>;
}

async function PassoMeta() {
  const api = await apiDaRequisicao();
  const [resposta, acervos] = await Promise.all([api.GET("/v1/clepsidra").catch(() => null), obterAcervos().catch(() => null)]);
  const clepsidra = resposta?.data;
  if (!clepsidra || !acervos) return <Indisponivel texto="Não foi possível carregar as metas agora." />;

  return (
    <EditorMetas
      ano={Number(clepsidra.anoAtual)}
      acervos={clepsidra.acervos.map((t) => ({
        tipo: t.acervo,
        nome: acervos.find((a) => a.tipo === t.acervo)?.nomeTematico ?? t.acervo,
        meta: t.meta === null || t.meta === undefined ? null : Number(t.meta),
      }))}
      editavel
      sempreAberto
    />
  );
}

async function PassoTema() {
  const api = await apiDaRequisicao();
  const resposta = await api.GET("/v1/eu/preferencias").catch(() => null);
  return <SeletorTema temaAtual={resposta?.data?.tema ?? TEMA_PADRAO} />;
}
