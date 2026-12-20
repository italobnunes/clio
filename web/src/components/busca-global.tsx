"use client";

import Link from "next/link";
import { createContext, use, useCallback, useEffect, useId, useMemo, useState, type ReactNode } from "react";
import { Dialog, DialogContent, DialogDescription, DialogTitle } from "@/components/ui/dialog";
import { Icones } from "@/components/icones";

type ContextoBusca = { abrir: () => void };
const Contexto = createContext<ContextoBusca | null>(null);

/** Abre a busca global de qualquer lugar da casca (botões e atalhos). */
export function useBuscaGlobal() {
  const contexto = use(Contexto);
  if (!contexto) throw new Error("useBuscaGlobal precisa estar dentro de <BuscaGlobal>.");
  return contexto;
}

function ehCampoDeTexto(alvo: EventTarget | null) {
  return (
    alvo instanceof HTMLElement &&
    (alvo.isContentEditable || ["INPUT", "TEXTAREA", "SELECT"].includes(alvo.tagName))
  );
}

/**
 * Busca global (docs/03 §2.4): abre com `/` ou Ctrl/Cmd+K. Os resultados chegam com a
 * entrega 1.3; aqui fica a casca: atalhos, foco e acessibilidade do diálogo.
 */
export function BuscaGlobal({ children }: { children: ReactNode }) {
  const [aberta, setAberta] = useState(false);
  const [termo, setTermo] = useState("");
  const idCampo = useId();
  const abrir = useCallback(() => setAberta(true), []);

  useEffect(() => {
    function aoTeclar(evento: KeyboardEvent) {
      const atalhoK = evento.key.toLowerCase() === "k" && (evento.ctrlKey || evento.metaKey);
      const atalhoBarra = evento.key === "/" && !evento.ctrlKey && !evento.metaKey && !ehCampoDeTexto(evento.target);
      if (atalhoK || atalhoBarra) {
        evento.preventDefault();
        setAberta(true);
      }
    }
    window.addEventListener("keydown", aoTeclar);
    return () => window.removeEventListener("keydown", aoTeclar);
  }, []);

  const valor = useMemo(() => ({ abrir }), [abrir]);

  return (
    <Contexto value={valor}>
      {children}
      <Dialog
        open={aberta}
        onOpenChange={(aberto) => {
          setAberta(aberto);
          if (!aberto) setTermo("");
        }}
      >
        <DialogContent className="top-[12vh] translate-y-0 gap-0 p-0 sm:max-w-xl">
          <DialogTitle className="sr-only">Buscar</DialogTitle>
          <DialogDescription className="sr-only">Busque livros, filmes e séries.</DialogDescription>
          <div className="flex items-center gap-3 border-b border-border px-4">
            <Icones.buscar aria-hidden className="size-5 text-text-secondary" />
            <label htmlFor={idCampo} className="sr-only">
              Buscar obras
            </label>
            <input
              id={idCampo}
              type="search"
              autoFocus
              autoComplete="off"
              value={termo}
              onChange={(e) => setTermo(e.target.value)}
              placeholder="Buscar livros, filmes e séries"
              className="h-14 flex-1 bg-transparent text-base text-text outline-none placeholder:text-text-tertiary"
            />
          </div>
          <div className="px-4 py-8 text-center text-sm text-text-secondary" aria-live="polite">
            {termo.trim() ? (
              <div className="flex flex-col items-center gap-3">
                <p>A busca de obras ainda não está disponível.</p>
                <Link
                  href="/obras/nova"
                  onClick={() => {
                    setAberta(false);
                    setTermo("");
                  }}
                  className="text-accent-text underline-offset-4 hover:underline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent"
                >
                  Cadastrar uma obra à mão
                </Link>
              </div>
            ) : (
              <p>Digite o título de um livro, filme ou série.</p>
            )}
          </div>
        </DialogContent>
      </Dialog>
    </Contexto>
  );
}

/** Botão da busca: com rótulo e atalho na barra lateral, só ícone no header do mobile. */
export function BotaoBusca({ compacto = false }: { compacto?: boolean }) {
  const { abrir } = useBuscaGlobal();

  if (compacto) {
    return (
      <button
        type="button"
        onClick={abrir}
        aria-label="Buscar"
        className="flex size-10 items-center justify-center rounded-md text-text-secondary transition-colors hover:bg-surface-raised hover:text-text"
      >
        <Icones.buscar aria-hidden className="size-5" />
      </button>
    );
  }

  return (
    <button
      type="button"
      onClick={abrir}
      className="flex h-10 w-full items-center gap-3 rounded-md border border-border px-3 text-sm text-text-secondary transition-colors hover:bg-surface-raised hover:text-text"
    >
      <Icones.buscar aria-hidden className="size-4" />
      <span className="flex-1 text-left">Buscar</span>
      <kbd className="rounded border border-border px-1.5 font-sans text-xs text-text-tertiary">Ctrl K</kbd>
    </button>
  );
}
