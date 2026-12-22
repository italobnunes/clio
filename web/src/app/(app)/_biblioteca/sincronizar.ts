"use client";

import { ehFalhaDeRede, enfileirar, listarFila, tirarDaFila, type ItemFila } from "@/lib/fila-offline";
import type { ModoProgresso } from "@/lib/biblioteca";
import { atualizarProgresso, type ResultadoBiblioteca } from "../obras/[id]/acoes";

export const MENSAGEM_GUARDADA =
  "Sem conexão: a atualização ficou guardada neste aparelho e será enviada quando a conexão voltar.";
export const MENSAGEM_SEM_CONEXAO = "Sem conexão. Tente de novo quando a conexão voltar.";

/** Resultado de uma ação feita sem rede: o servidor do app nem foi alcançado. */
export const SEM_CONEXAO: ResultadoBiblioteca = { ok: false, mensagem: MENSAGEM_SEM_CONEXAO };

/** Chama uma Server Action; sem rede, devolve um erro em vez de derrubar a tela. */
export async function chamar(acao: () => Promise<ResultadoBiblioteca>): Promise<ResultadoBiblioteca> {
  try {
    return await acao();
  } catch (erro) {
    if (ehFalhaDeRede(erro)) return SEM_CONEXAO;
    throw erro;
  }
}

/**
 * Atualiza o progresso; sem rede, guarda na fila offline com a mesma chave e devolve o aviso.
 * É o único caminho de escrita que funciona offline na fase 1 (D20).
 */
export async function atualizarProgressoOuGuardar(
  item: Omit<ItemFila, "registradoEm" | "chave">,
  chave: string,
): Promise<ResultadoBiblioteca> {
  const { obraId, registroId, valor, modo, totalPaginas } = item;
  try {
    return await atualizarProgresso(obraId, registroId, valor, modo, totalPaginas, chave);
  } catch (erro) {
    if (!ehFalhaDeRede(erro)) throw erro;
    await enfileirar({ ...item, chave, registradoEm: new Date().toISOString() });
    return { ok: false, mensagem: MENSAGEM_GUARDADA, guardada: true };
  }
}

export type ResumoSincronizacao = { enviadas: number; recusadas: string[]; restantes: number };

let emAndamento: Promise<ResumoSincronizacao> | null = null;

/**
 * Envia a fila na ordem em que foi feita, cada item com a sua chave (reenvio não duplica). Para
 * no primeiro sem resposta (rede ou API fora do ar) e tenta de novo depois. Um item recusado de
 * vez (registro mudou, sumiu ou dado inválido) sai da fila e é contado em `recusadas`.
 * Entre abas, o Web Locks evita dois envios ao mesmo tempo.
 */
export function sincronizarFila(): Promise<ResumoSincronizacao> {
  emAndamento ??= (async () => {
    const enviar = () => enviarFila();
    const resumo = navigator.locks ? await navigator.locks.request("clio-fila-progresso", enviar) : await enviar();
    return resumo;
  })().finally(() => {
    emAndamento = null;
  });
  return emAndamento;
}

async function enviarFila(): Promise<ResumoSincronizacao> {
  const resumo: ResumoSincronizacao = { enviadas: 0, recusadas: [], restantes: 0 };
  const fila = await listarFila();
  for (const [i, item] of fila.entries()) {
    let resultado: ResultadoBiblioteca;
    try {
      resultado = await atualizarProgresso(item.obraId, item.registroId, item.valor, item.modo as ModoProgresso | null, item.totalPaginas, item.chave, item.registradoEm);
    } catch {
      resumo.restantes = fila.length - i;
      return resumo;
    }

    const definitivo = resultado.ok || resultado.registro !== undefined || resultado.campos !== undefined;
    if (!definitivo) {
      resumo.restantes = fila.length - i;
      return resumo;
    }

    await tirarDaFila(item.chave);
    if (resultado.ok) resumo.enviadas++;
    else resumo.recusadas.push(item.titulo);
  }
  return resumo;
}
