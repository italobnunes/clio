"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useRef, useState, useTransition } from "react";
import { Button } from "@/components/ui/button";
import { Dialog, DialogContent, DialogDescription, DialogTitle } from "@/components/ui/dialog";
import { ROTULO_STATUS, temporadasDe, type ItemBiblioteca, type Registro } from "@/lib/biblioteca";
import { mudarStatus, type ResultadoBiblioteca } from "../obras/[id]/acoes";
import { atualizarProgressoOuGuardar, chamar } from "./sincronizar";
import { PainelProgresso } from "../obras/[id]/progresso";
import { RitualEncerramento } from "../obras/[id]/ritual";

/**
 * Progresso rápido (docs/03 §2.1): o painel da página da obra num diálogo, para atualizar
 * da biblioteca ou do ＋ Registrar sem sair da lista. Ao salvar, a lista é recarregada.
 */
export function ProgressoRapido({ item, rotulo = "Atualizar" }: { item: ItemBiblioteca; rotulo?: string }) {
  const router = useRouter();
  const [aberto, setAberto] = useState(false);
  // O estado do diálogo acompanha as respostas; ao reabrir, volta ao da lista.
  const [estado, setEstado] = useState<Pick<Registro, "status" | "progresso" | "atualizadoEm">>(item);
  const [erro, setErro] = useState<string | null>(null);
  const [aviso, setAviso] = useState("");
  // Sem rede, a atualização de progresso fica na fila offline: um aviso, não um erro.
  const [guardada, setGuardada] = useState(false);
  const [pendente, iniciar] = useTransition();
  // Ao concluir, o diálogo vira o ritual de encerramento (docs/04 §1.4) em vez de fechar.
  const [ritual, setRitual] = useState<Registro | null>(null);
  const chaves = useRef(new Map<string, string>());
  // Ao concluir, a obra sai da lista junto com o botão que abriu o diálogo.
  const saiuDaLista = useRef(false);
  // Sem DialogTrigger, o Radix não sabe para onde devolver o foco: volta a este botão.
  const botaoRef = useRef<HTMLButtonElement>(null);
  const obra = item.obra;

  function executar(intencao: string, acao: (chave: string) => Promise<ResultadoBiblioteca>, sucesso: string, fechar = false) {
    const chave = chaves.current.get(intencao) ?? crypto.randomUUID();
    chaves.current.set(intencao, chave);
    setErro(null);
    iniciar(async () => {
      const resultado = await chamar(() => acao(chave));
      const semResposta = !resultado.ok && resultado.registro === undefined && !resultado.campos;
      if (!semResposta) chaves.current.delete(intencao);
      const registro = resultado.ok ? resultado.registro : resultado.registro;
      if (registro) setEstado(registro);
      if (resultado.ok) {
        setAviso(sucesso);
        if (registro?.status === "concluido") {
          saiuDaLista.current = item.status !== "concluido";
          setRitual(registro);
        } else if (fechar) {
          setAberto(false);
        }
      } else {
        setErro(resultado.mensagem);
        setGuardada(resultado.guardada === true);
      }
      // Concluída, a obra sai desta lista e o diálogo junto: a lista só recarrega quando o ritual fechar.
      if (registro?.status !== "concluido") router.refresh();
    });
  }

  return (
    <>
      <Button
        ref={botaoRef}
        size="sm"
        variant="outline"
        onClick={() => {
          setEstado(item);
          setErro(null);
          setRitual(null);
          setAberto(true);
        }}
        aria-label={`${rotulo} o progresso de ${obra.titulo}`}
      >
        {rotulo}
      </Button>
      <p role="status" className="sr-only">
        {aviso}
      </p>
      <Dialog
        open={aberto}
        onOpenChange={(abrir) => {
          setAberto(abrir);
          if (!abrir && ritual) router.refresh(); // nota, lucerna e onde consumiu aparecem na lista
        }}
      >
        <DialogContent
          className="max-w-md"
          onCloseAutoFocus={(e) => {
            if (saiuDaLista.current) {
              saiuDaLista.current = false;
              e.preventDefault();
              document.getElementById("conteudo")?.focus();
            } else {
              e.preventDefault();
              botaoRef.current?.focus();
            }
          }}
        >
          {ritual ? (
            <RitualEncerramento
              obraId={obra.id}
              titulo={obra.titulo}
              registro={ritual}
              tipo={obra.tipo}
              perguntarData
              onRegistro={setRitual}
              onFechar={() => {
                setAberto(false);
                router.refresh();
              }}
            />
          ) : (
          <>
          <DialogTitle>{obra.titulo}</DialogTitle>
          <DialogDescription>
            {[ROTULO_STATUS[estado.status], obra.creditoPrincipal].filter(Boolean).join(" · ")}
          </DialogDescription>
          {erro && (
            <p
              role={guardada ? "status" : "alert"}
              className={guardada
                ? "rounded-md border border-border px-3 py-2 text-sm text-text-secondary"
                : "rounded-md border border-danger/50 px-3 py-2 text-sm text-danger"}
            >
              {erro}
            </p>
          )}
          <PainelProgresso
            registro={estado}
            tipo={obra.tipo}
            temporadas={temporadasDe(obra)}
            situacao={obra.situacaoPublicacao ?? null}
            acoes={{
              pendente,
              onAtualizar: (valor, modo, total, frase) =>
                executar(`${estado.atualizadoEm}:${valor}:${modo}:${total}`,
                  (chave) =>
                    atualizarProgressoOuGuardar(
                      { obraId: obra.id, registroId: item.registroId, titulo: obra.titulo, valor, modo, totalPaginas: total },
                      chave,
                    ),
                  frase),
              onConcluirHoje: () =>
                executar(`${estado.atualizadoEm}:concluir`,
                  (chave) => mudarStatus(obra.id, item.registroId, "concluido", null, null, chave),
                  `${obra.titulo} concluído.`, true),
            }}
          />
          <Link
            href={`/obras/${obra.id}`}
            className="self-start rounded text-sm text-accent-text underline-offset-4 outline-none hover:underline focus-visible:ring-2 focus-visible:ring-accent/60"
          >
            Abrir a página da obra
          </Link>
          </>
          )}
        </DialogContent>
      </Dialog>
    </>
  );
}
