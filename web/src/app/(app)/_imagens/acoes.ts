"use server";

import { redirect } from "next/navigation";
import { apiDaRequisicao, type ProblemaDaApi } from "@/lib/api/client";
import type { Imagem } from "@/lib/imagens";

export type EnvioImagem = { ok: true; id: string; url: string; tipo: string } | { ok: false; mensagem: string };
export type ResultadoImagem = { ok: true; imagem: Imagem | null } | { ok: false; mensagem: string };

const SEM_SERVIDOR = { ok: false, mensagem: "Não foi possível falar com o servidor agora. Tente novamente em instantes." } as const;

function primeiroErro(erro: unknown) {
  const problema = (erro ?? {}) as ProblemaDaApi;
  return Object.values(problema.errors ?? {})[0]?.[0] ?? problema.title ?? undefined;
}

/** Autoriza o envio: o navegador manda o arquivo direto para o armazenamento, com PUT na URL. */
export async function pedirEnvioImagem(tipo: string, tamanho: number, chave: string): Promise<EnvioImagem> {
  const api = await apiDaRequisicao();
  const resposta = await api
    .POST("/v1/imagens/envios", { params: { header: { "Idempotency-Key": chave } }, body: { tipo, tamanho } })
    .catch(() => null);
  if (!resposta) return SEM_SERVIDOR;
  if (resposta.data) return { ok: true, id: resposta.data.id, url: resposta.data.url, tipo: resposta.data.tipo };
  if (resposta.response.status === 401) redirect("/entrar");
  return { ok: false, mensagem: primeiroErro(resposta.error) ?? "Não foi possível enviar a imagem." };
}

/** Confirma a capa enviada (ou tira, com envioId null). */
export async function definirCapa(obraId: string, envioId: string | null): Promise<ResultadoImagem> {
  const api = await apiDaRequisicao();
  const resposta = await (envioId
    ? api.PUT("/v1/obras/{id}/capa", { params: { path: { id: obraId } }, body: { envioId } })
    : api.DELETE("/v1/obras/{id}/capa", { params: { path: { id: obraId } } })
  ).catch(() => null);
  return tratar(resposta, `/obras/${obraId}`, {
    403: "Só quem cadastrou troca a capa, enquanto a obra aguarda validação.",
    404: "Esta obra não está mais disponível.",
  });
}

/** Confirma o avatar enviado (ou tira, com envioId null). */
export async function definirAvatar(envioId: string | null): Promise<ResultadoImagem> {
  const api = await apiDaRequisicao();
  const resposta = await (envioId
    ? api.PUT("/v1/eu/avatar", { body: { envioId } })
    : api.DELETE("/v1/eu/avatar")
  ).catch(() => null);
  return tratar(resposta, "/perfil", {});
}

async function tratar(
  resposta: { data?: unknown; error?: unknown; response: Response } | null,
  destino: string,
  mensagens: Partial<Record<number, string>>,
): Promise<ResultadoImagem> {
  if (!resposta) return SEM_SERVIDOR;
  const status = resposta.response.status;
  if (status === 204) return { ok: true, imagem: null };
  if (resposta.data) return { ok: true, imagem: resposta.data as Imagem };
  if (status === 401) redirect(`/entrar?destino=${encodeURIComponent(destino)}`);
  return {
    ok: false,
    mensagem: mensagens[status] ?? (status === 400 ? primeiroErro(resposta.error) : undefined) ?? "Algo deu errado. Tente novamente.",
  };
}
