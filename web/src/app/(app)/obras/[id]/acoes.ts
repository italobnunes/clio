"use server";

import { redirect } from "next/navigation";
import { apiDaRequisicao, type ProblemaDaApi } from "@/lib/api/client";
import type { Anotacao, Anotacoes, TipoAnotacao } from "@/lib/anotacoes";
import type { DataAproximada, ModoProgresso, Registro, StatusRegistro } from "@/lib/biblioteca";

/**
 * Resultado das ações da biblioteca na página da obra. Em caso de conflito (o registro mudou
 * em outro aparelho), volta o registro atual para a tela se acertar.
 */
export type ResultadoBiblioteca =
  | { ok: true; registro: Registro | null }
  | { ok: false; mensagem: string; campos?: Record<string, string[]>; registro?: Registro | null };

type Resposta = { data?: Registro; error?: unknown; response: Response } | null;

const SEM_SERVIDOR: ResultadoBiblioteca = {
  ok: false,
  mensagem: "Não foi possível falar com o servidor agora. Tente novamente em instantes.",
};

/** Cada ação recebe a chave de idempotência gerada no navegador para aquela intenção. */
function cabecalho(chave: string) {
  return { "Idempotency-Key": chave };
}

export async function adicionarABiblioteca(
  obraId: string,
  status: StatusRegistro,
  data: DataAproximada | null,
  chave: string,
): Promise<ResultadoBiblioteca> {
  const api = await apiDaRequisicao();
  const resposta = await api
    .POST("/v1/registros", { params: { header: cabecalho(chave) }, body: { obraId, status, data } })
    .catch(() => null);
  return tratar(resposta, obraId);
}

export async function mudarStatus(
  obraId: string,
  registroId: string,
  para: StatusRegistro,
  data: DataAproximada | null,
  motivo: string | null,
  chave: string,
): Promise<ResultadoBiblioteca> {
  const api = await apiDaRequisicao();
  const resposta = await api
    .POST("/v1/registros/{id}/transicoes", {
      params: { path: { id: registroId }, header: cabecalho(chave) },
      body: { para, data, motivo },
    })
    .catch(() => null);
  return tratar(resposta, obraId);
}

export async function consumirDeNovo(
  obraId: string,
  registroId: string,
  data: DataAproximada | null,
  chave: string,
): Promise<ResultadoBiblioteca> {
  const api = await apiDaRequisicao();
  const resposta = await api
    .POST("/v1/registros/{id}/ciclos", { params: { path: { id: registroId }, header: cabecalho(chave) }, body: { data } })
    .catch(() => null);
  return tratar(resposta, obraId);
}

export async function atualizarProgresso(
  obraId: string,
  registroId: string,
  valor: number,
  modo: ModoProgresso | null,
  totalPaginas: number | null,
  chave: string,
): Promise<ResultadoBiblioteca> {
  const api = await apiDaRequisicao();
  const resposta = await api
    .POST("/v1/registros/{id}/progresso", {
      params: { path: { id: registroId }, header: cabecalho(chave) },
      body: { valor, modo, totalPaginas },
    })
    .catch(() => null);
  return tratar(resposta, obraId);
}

export async function removerDaBiblioteca(obraId: string, registroId: string, chave: string): Promise<ResultadoBiblioteca> {
  const api = await apiDaRequisicao();
  const resposta = await api
    .DELETE("/v1/registros/{id}", { params: { path: { id: registroId }, header: cabecalho(chave) } })
    .catch(() => null);
  if (!resposta) return SEM_SERVIDOR;
  if (resposta.response.status === 401) redirect(destinoEntrar(obraId));
  // 404: já não estava na biblioteca, que é o que se queria.
  if (resposta.response.ok || resposta.response.status === 404) return { ok: true, registro: null };
  return { ok: false, mensagem: "Não foi possível tirar a obra da biblioteca. Tente novamente." };
}

async function tratar(resposta: Resposta, obraId: string): Promise<ResultadoBiblioteca> {
  if (!resposta) return SEM_SERVIDOR;
  if (resposta.data) return { ok: true, registro: resposta.data };

  const problema = (resposta.error ?? {}) as ProblemaDaApi;
  switch (resposta.response.status) {
    case 400:
      return { ok: false, mensagem: primeiroErro(problema) ?? "Confira os dados.", campos: problema.errors };
    case 401:
      redirect(destinoEntrar(obraId));
    case 404:
      return { ok: false, mensagem: "Esta obra não está mais disponível.", registro: await registroAtual(obraId) };
    case 409:
      if (problema.codigo === "registro_existente" || problema.codigo === "transicao_invalida") {
        return {
          ok: false,
          mensagem: "O registro mudou em outro lugar. Atualizamos o status para você conferir.",
          registro: await registroAtual(obraId),
        };
      }
      return { ok: false, mensagem: problema.title ?? "Tente novamente em instantes." };
    default:
      return { ok: false, mensagem: "Algo deu errado. Tente novamente." };
  }
}

async function registroAtual(obraId: string): Promise<Registro | null> {
  const api = await apiDaRequisicao();
  const resposta = await api.GET("/v1/obras/{obraId}/registro", { params: { path: { obraId } } }).catch(() => null);
  return resposta?.data ?? null;
}

function primeiroErro(problema: ProblemaDaApi) {
  return Object.values(problema.errors ?? {})[0]?.[0];
}

function destinoEntrar(obraId: string) {
  return `/entrar?destino=${encodeURIComponent(`/obras/${obraId}`)}`;
}

// ---------- Anotações (1.7) ----------

export type ResultadoAnotacao =
  | { ok: true; anotacao: Anotacao | null }
  | { ok: false; mensagem: string; campos?: Record<string, string[]>; definitivo: boolean };

type CorpoAnotacao = { texto?: string; spoiler?: boolean; ancora?: { modo: ModoProgresso; valor: number } | null };

/** Lista atual das anotações da obra (para recarregar depois de mudar o progresso). */
export async function listarAnotacoes(obraId: string): Promise<Anotacoes | null> {
  const api = await apiDaRequisicao();
  const resposta = await api.GET("/v1/obras/{obraId}/anotacoes", { params: { path: { obraId } } }).catch(() => null);
  return resposta?.data ?? null;
}

export async function criarAnotacao(
  obraId: string,
  registroId: string,
  tipo: TipoAnotacao,
  corpo: CorpoAnotacao,
  chave: string,
): Promise<ResultadoAnotacao> {
  const api = await apiDaRequisicao();
  const resposta = await api
    .POST("/v1/registros/{id}/anotacoes", {
      params: { path: { id: registroId }, header: cabecalho(chave) },
      body: { tipo, texto: corpo.texto ?? "", spoiler: corpo.spoiler ?? false, ancora: corpo.ancora ?? null },
    })
    .catch(() => null);
  return tratarAnotacao(resposta, obraId);
}

export async function editarAnotacao(obraId: string, anotacaoId: string, corpo: CorpoAnotacao, chave: string): Promise<ResultadoAnotacao> {
  const api = await apiDaRequisicao();
  const resposta = await api
    .PATCH("/v1/anotacoes/{id}", {
      params: { path: { id: anotacaoId }, header: cabecalho(chave) },
      body: { texto: corpo.texto ?? null, spoiler: corpo.spoiler ?? null, ancora: corpo.ancora ?? null },
    })
    .catch(() => null);
  return tratarAnotacao(resposta, obraId);
}

export async function removerAnotacao(obraId: string, anotacaoId: string, chave: string): Promise<ResultadoAnotacao> {
  const api = await apiDaRequisicao();
  const resposta = await api
    .DELETE("/v1/anotacoes/{id}", { params: { path: { id: anotacaoId }, header: cabecalho(chave) } })
    .catch(() => null);
  if (!resposta) return { ok: false, mensagem: "Não foi possível falar com o servidor agora. Tente novamente em instantes.", definitivo: false };
  if (resposta.response.status === 401) redirect(destinoEntrar(obraId));
  // 404: já tinha sido apagada, que é o que se queria.
  if (resposta.response.ok || resposta.response.status === 404) return { ok: true, anotacao: null };
  return { ok: false, mensagem: "Não foi possível apagar a anotação. Tente novamente.", definitivo: true };
}

async function tratarAnotacao(
  resposta: { data?: Anotacao; error?: unknown; response: Response } | null,
  obraId: string,
): Promise<ResultadoAnotacao> {
  if (!resposta) return { ok: false, mensagem: "Não foi possível falar com o servidor agora. Tente novamente em instantes.", definitivo: false };
  if (resposta.data) return { ok: true, anotacao: resposta.data };
  const problema = (resposta.error ?? {}) as ProblemaDaApi;
  switch (resposta.response.status) {
    case 400:
      return { ok: false, mensagem: primeiroErro(problema) ?? "Confira a anotação.", campos: problema.errors, definitivo: true };
    case 401:
      redirect(destinoEntrar(obraId));
    case 404:
      return { ok: false, mensagem: "Esta anotação ou obra não está mais na sua biblioteca.", definitivo: true };
    default:
      return { ok: false, mensagem: "Algo deu errado. Tente novamente.", definitivo: false };
  }
}
