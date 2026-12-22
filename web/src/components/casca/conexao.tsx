"use client";

import { useRouter } from "next/navigation";
import { useCallback, useEffect, useState, useSyncExternalStore } from "react";
import { sincronizarFila } from "@/app/(app)/_biblioteca/sincronizar";
import { Icones } from "@/components/icones";
import { aoMudarAFila, listarFila } from "@/lib/fila-offline";
import { plural } from "@/lib/obras";

/** Em desenvolvimento o service worker atrapalha o recarregamento a quente: só com NEXT_PUBLIC_SW=1. */
const COM_SERVICE_WORKER = process.env.NODE_ENV === "production" || process.env.NEXT_PUBLIC_SW === "1";

function assinarConexao(callback: () => void) {
  window.addEventListener("online", callback);
  window.addEventListener("offline", callback);
  return () => {
    window.removeEventListener("online", callback);
    window.removeEventListener("offline", callback);
  };
}

const online = () => navigator.onLine;
const onlineNoServidor = () => true;

type Aviso = { tipo: "enviadas"; total: number } | { tipo: "recusadas"; titulos: string[] } | null;

/**
 * Conexão e fila offline (D20, entrega 1.14), presente em toda a área logada: registra o service
 * worker, mostra quando não há rede e quantas atualizações esperam, e envia a fila ao voltar a
 * conexão, ao abrir o app e ao voltar para a aba.
 */
export function Conexao() {
  const router = useRouter();
  const conectado = useSyncExternalStore(assinarConexao, online, onlineNoServidor);
  const [pendentes, setPendentes] = useState(0);
  const [aviso, setAviso] = useState<Aviso>(null);

  useEffect(() => {
    if (!COM_SERVICE_WORKER || !("serviceWorker" in navigator)) return;
    navigator.serviceWorker.register("/sw.js", { scope: "/", updateViaCache: "none" }).catch(() => undefined);
  }, []);

  const contar = useCallback(() => {
    listarFila()
      .then((fila) => setPendentes(fila.length))
      .catch(() => setPendentes(0));
  }, []);

  const enviar = useCallback(async () => {
    if (!navigator.onLine) return;
    const fila = await listarFila().catch(() => []);
    if (fila.length === 0) return;
    const resumo = await sincronizarFila();
    if (resumo.recusadas.length > 0) setAviso({ tipo: "recusadas", titulos: resumo.recusadas });
    else if (resumo.enviadas > 0) setAviso({ tipo: "enviadas", total: resumo.enviadas });
    if (resumo.enviadas > 0 || resumo.recusadas.length > 0) router.refresh();
  }, [router]);

  useEffect(() => {
    contar();
    const pararFila = aoMudarAFila(contar);
    const aoVoltar = () => void enviar();
    const inicio = setTimeout(aoVoltar, 0); // ao abrir o app: fora do corpo do efeito
    const aoMostrar = () => document.visibilityState === "visible" && void enviar();
    window.addEventListener("online", aoVoltar);
    document.addEventListener("visibilitychange", aoMostrar);
    return () => {
      clearTimeout(inicio);
      pararFila();
      window.removeEventListener("online", aoVoltar);
      document.removeEventListener("visibilitychange", aoMostrar);
    };
  }, [contar, enviar]);

  useEffect(() => {
    if (aviso?.tipo !== "enviadas") return;
    const tempo = setTimeout(() => setAviso(null), 5000);
    return () => clearTimeout(tempo);
  }, [aviso]);

  const texto = !conectado
    ? pendentes > 0
      ? `Sem conexão. ${plural(pendentes, "atualização guardada", "atualizações guardadas")} neste aparelho.`
      : "Sem conexão. Mostrando o que este aparelho guardou."
    : pendentes > 0
      ? `${plural(pendentes, "atualização feita sem conexão aguarda", "atualizações feitas sem conexão aguardam")} envio.`
      : aviso?.tipo === "enviadas"
        ? `${plural(aviso.total, "atualização feita sem conexão foi enviada", "atualizações feitas sem conexão foram enviadas")}.`
        : aviso?.tipo === "recusadas"
          ? `Não aplicada, porque o registro mudou depois em outro lugar: ${aviso.titulos.join(", ")}.`
          : null;

  return (
    <div role="status" aria-live="polite" className="pointer-events-none fixed inset-x-0 bottom-24 z-40 flex justify-center px-4 lg:bottom-6 lg:pl-60">
      {texto && (
        <p className="pointer-events-auto flex max-w-md items-center gap-2 rounded-full border border-border bg-surface-raised px-4 py-2 text-sm text-text shadow-lg">
          {!conectado && <Icones.semConexao aria-hidden className="size-4 shrink-0 text-accent-text" />}
          <span>{texto}</span>
          {aviso?.tipo === "recusadas" && conectado && pendentes === 0 && (
            <button
              type="button"
              onClick={() => setAviso(null)}
              className="rounded-full p-1 text-text-secondary outline-none hover:text-text focus-visible:ring-2 focus-visible:ring-accent/60"
            >
              <Icones.remover aria-hidden className="size-4" />
              <span className="sr-only">Fechar aviso</span>
            </button>
          )}
        </p>
      )}
    </div>
  );
}
