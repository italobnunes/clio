"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useRef, useState, useTransition } from "react";
import { Button } from "@/components/ui/button";
import { Dialog, DialogContent, DialogDescription, DialogTitle } from "@/components/ui/dialog";
import { ROTULO_STATUS, temporadasDe, type ItemBiblioteca, type Registro } from "@/lib/biblioteca";
import { atualizarProgresso, mudarStatus, type ResultadoBiblioteca } from "../obras/[id]/acoes";
import { PainelProgresso } from "../obras/[id]/progresso";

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
  const [pendente, iniciar] = useTransition();
  const chaves = useRef(new Map<string, string>());
  // Ao concluir, a obra sai da lista junto com o botão que abriu o diálogo.
  const saiuDaLista = useRef(false);
  const obra = item.obra;

  function executar(intencao: string, acao: (chave: string) => Promise<ResultadoBiblioteca>, sucesso: string, fechar = false) {
    const chave = chaves.current.get(intencao) ?? crypto.randomUUID();
    chaves.current.set(intencao, chave);
    setErro(null);
    iniciar(async () => {
      const resultado = await acao(chave);
      const semResposta = !resultado.ok && resultado.registro === undefined && !resultado.campos;
      if (!semResposta) chaves.current.delete(intencao);
      const registro = resultado.ok ? resultado.registro : resultado.registro;
      if (registro) setEstado(registro);
      if (resultado.ok) {
        setAviso(sucesso);
        if (fechar || registro?.status === "concluido") {
          saiuDaLista.current = item.status !== "concluido";
          setAberto(false);
        }
      } else {
        setErro(resultado.mensagem);
      }
      router.refresh();
    });
  }

  return (
    <>
      <Button
        size="sm"
        variant="outline"
        onClick={() => {
          setEstado(item);
          setErro(null);
          setAberto(true);
        }}
        aria-label={`${rotulo} o progresso de ${obra.titulo}`}
      >
        {rotulo}
      </Button>
      <p role="status" className="sr-only">
        {aviso}
      </p>
      <Dialog open={aberto} onOpenChange={setAberto}>
        <DialogContent
          className="max-w-md"
          onCloseAutoFocus={(e) => {
            if (saiuDaLista.current) {
              saiuDaLista.current = false;
              e.preventDefault();
              document.getElementById("conteudo")?.focus();
            }
          }}
        >
          <DialogTitle>{obra.titulo}</DialogTitle>
          <DialogDescription>
            {[ROTULO_STATUS[estado.status], obra.creditoPrincipal].filter(Boolean).join(" · ")}
          </DialogDescription>
          {erro && (
            <p role="alert" className="rounded-md border border-danger/50 px-3 py-2 text-sm text-danger">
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
                  (chave) => atualizarProgresso(obra.id, item.registroId, valor, modo, total, chave), frase),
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
        </DialogContent>
      </Dialog>
    </>
  );
}
