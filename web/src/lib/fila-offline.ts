"use client";

import type { ModoProgresso } from "@/lib/biblioteca";

/**
 * Fila offline de progresso (D20, entrega 1.14), em IndexedDB: sobrevive a recarregar a página e
 * a fechar o app. Cada item leva a sua Idempotency-Key, então reenviar nunca duplica, e a hora em
 * que a pessoa fez a atualização, para a API recusar o que ficou velho. Como o progresso é um
 * valor absoluto, só a última atualização de cada registro importa: uma nova substitui a anterior.
 */

export type ItemFila = {
  chave: string;
  registroId: string;
  obraId: string;
  titulo: string;
  valor: number;
  modo: ModoProgresso | null;
  totalPaginas: number | null;
  /** ISO, no relógio do aparelho. */
  registradoEm: string;
};

const BANCO = "clio";
const LOJA = "fila-progresso";
const EVENTO = "clio:fila-mudou";

function abrir(): Promise<IDBDatabase> {
  return new Promise((resolver, rejeitar) => {
    const pedido = indexedDB.open(BANCO, 1);
    pedido.onupgradeneeded = () => {
      const loja = pedido.result.createObjectStore(LOJA, { keyPath: "chave" });
      loja.createIndex("registroId", "registroId");
    };
    pedido.onsuccess = () => resolver(pedido.result);
    pedido.onerror = () => rejeitar(pedido.error);
  });
}

async function transacao<T>(modo: IDBTransactionMode, fazer: (loja: IDBObjectStore) => IDBRequest<T> | void): Promise<T | undefined> {
  const banco = await abrir();
  try {
    return await new Promise<T | undefined>((resolver, rejeitar) => {
      const tx = banco.transaction(LOJA, modo);
      const pedido = fazer(tx.objectStore(LOJA));
      tx.oncomplete = () => resolver(pedido ? pedido.result : undefined);
      tx.onerror = () => rejeitar(tx.error);
      tx.onabort = () => rejeitar(tx.error);
    });
  } finally {
    banco.close();
  }
}

function avisar() {
  window.dispatchEvent(new Event(EVENTO));
}

/** Guarda uma atualização; a que já estava na fila para o mesmo registro sai. */
export async function enfileirar(item: ItemFila) {
  await transacao("readwrite", (loja) => {
    const anteriores = loja.index("registroId").openCursor(IDBKeyRange.only(item.registroId));
    anteriores.onsuccess = () => {
      const cursor = anteriores.result;
      if (cursor) {
        if (cursor.value.chave !== item.chave) cursor.delete();
        cursor.continue();
      } else {
        loja.put(item);
      }
    };
  });
  avisar();
}

export async function listarFila(): Promise<ItemFila[]> {
  const itens = (await transacao<ItemFila[]>("readonly", (loja) => loja.getAll())) ?? [];
  return itens.sort((a, b) => a.registradoEm.localeCompare(b.registradoEm));
}

export async function tirarDaFila(chave: string) {
  await transacao("readwrite", (loja) => loja.delete(chave));
  avisar();
}

/** Ao sair da conta: o que estava na fila era da pessoa que saiu. */
export async function esvaziarFila() {
  await transacao("readwrite", (loja) => loja.clear());
  avisar();
}

export function aoMudarAFila(callback: () => void) {
  window.addEventListener(EVENTO, callback);
  return () => window.removeEventListener(EVENTO, callback);
}

/** Falha de rede ao chamar uma Server Action (o servidor do app nem foi alcançado). */
export function ehFalhaDeRede(erro: unknown) {
  return erro instanceof TypeError || (typeof navigator !== "undefined" && !navigator.onLine);
}
