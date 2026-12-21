"use server";

import { redirect } from "next/navigation";
import type { EstadoFormulario } from "@/components/formulario";
import { apiDaRequisicao, type ProblemaDaApi } from "@/lib/api/client";
import { gravarSessao, limparSessao } from "@/lib/sessao";

/*
 * Server Actions de Configurações → conta (entrega 1.12). A API decide; aqui só se traduz a
 * resposta para o formulário. Campos com o mesmo nome em formulários diferentes da página
 * (ex.: "senha") ganham um nome próprio, para não repetir ids.
 */

const ERRO_GENERICO = "Não foi possível salvar agora. Tente novamente em instantes.";

function texto(dados: FormData, campo: string) {
  const valor = dados.get(campo);
  return typeof valor === "string" ? valor : "";
}

function falha(error: unknown, valores?: Record<string, string>, renomear: Record<string, string> = {}): EstadoFormulario {
  const p = (error ?? {}) as ProblemaDaApi;
  const campos = p.errors
    ? Object.fromEntries(Object.entries(p.errors).map(([campo, msgs]) => [renomear[campo] ?? campo, msgs]))
    : undefined;
  return { tipo: "erro", mensagem: p.title ?? ERRO_GENERICO, campos, valores };
}

export async function salvarPerfil(_: EstadoFormulario, dados: FormData): Promise<EstadoFormulario> {
  const valores = { nomeExibicao: texto(dados, "nomeExibicao"), fusoHorario: texto(dados, "fusoHorario") };
  const api = await apiDaRequisicao();
  const { data, error } = await api.PUT("/v1/eu/perfil", { body: valores }).catch(() => ({ data: undefined, error: undefined }));
  if (!data) return falha(error, valores);
  return { tipo: "sucesso", mensagem: "Perfil salvo.", valores: { nomeExibicao: data.nomeExibicao, fusoHorario: data.fusoHorario } };
}

/** Troca ou cria a senha. A API encerra as outras sessões e devolve tokens novos para esta. */
export async function definirSenha(_: EstadoFormulario, dados: FormData): Promise<EstadoFormulario> {
  const senhaAtual = texto(dados, "senhaAtual");
  const api = await apiDaRequisicao();
  const { data, error } = await api
    .PUT("/v1/eu/senha", { body: { senhaAtual: senhaAtual || null, novaSenha: texto(dados, "novaSenha") } })
    .catch(() => ({ data: undefined, error: undefined }));
  if (!data) return falha(error);

  await gravarSessao(data);
  return { tipo: "sucesso", mensagem: "Senha salva. As sessões em outros aparelhos foram encerradas." };
}

export async function trocarEmail(_: EstadoFormulario, dados: FormData): Promise<EstadoFormulario> {
  const novoEmail = texto(dados, "novoEmail").trim();
  const senha = texto(dados, "senhaEmail");
  const api = await apiDaRequisicao();
  const { response, error } = await api
    .POST("/v1/eu/email", { body: { novoEmail, senha: senha || null } })
    .catch(() => ({ response: undefined, error: undefined }));
  if (!response?.ok) return falha(error, { novoEmail }, { senha: "senhaEmail" });
  return {
    tipo: "sucesso",
    mensagem: `Enviamos um link para ${novoEmail}. A troca só vale depois de confirmar por lá; até lá, nada muda.`,
  };
}

export type ResultadoAcao = { ok: true } | { ok: false; mensagem: string };

export async function vincularGoogle(idToken: string): Promise<ResultadoAcao> {
  const api = await apiDaRequisicao();
  const { data, error } = await api.POST("/v1/eu/logins/google", { body: { idToken } }).catch(() => ({ data: undefined, error: undefined }));
  if (data) return { ok: true };
  const p = (error ?? {}) as ProblemaDaApi;
  return { ok: false, mensagem: Object.values(p.errors ?? {})[0]?.[0] ?? p.title ?? ERRO_GENERICO };
}

export async function desvincularLogin(provedor: string): Promise<ResultadoAcao> {
  const api = await apiDaRequisicao();
  const { response } = await api
    .DELETE("/v1/eu/logins/{provedor}", { params: { path: { provedor } } })
    .catch(() => ({ response: undefined }));
  return response?.ok ? { ok: true } : { ok: false, mensagem: ERRO_GENERICO };
}

export async function pedirExportacao(): Promise<ResultadoAcao> {
  const api = await apiDaRequisicao();
  const { response } = await api.POST("/v1/eu/exportacoes").catch(() => ({ response: undefined }));
  return response?.ok ? { ok: true } : { ok: false, mensagem: "Não foi possível pedir o arquivo agora. Tente novamente." };
}

/**
 * Exclui a conta. Com senha, a API bloqueia e encerra as sessões na hora; aqui se apagam os cookies.
 * Sem senha, a API só manda um link de confirmação ao e-mail da conta.
 */
export async function excluirConta(_: EstadoFormulario, dados: FormData): Promise<EstadoFormulario> {
  const senha = texto(dados, "senhaExclusao");
  const api = await apiDaRequisicao();
  const { data, response, error } = await api
    .POST("/v1/eu/exclusao", { body: { senha: senha || null } })
    .catch(() => ({ data: undefined, response: undefined, error: undefined }));
  if (!response?.ok) return falha(error, undefined, { senha: "senhaExclusao" });
  if (data?.confirmacaoPorEmail) {
    return { tipo: "sucesso", mensagem: "Enviamos um link de confirmação para o seu e-mail. A conta só é excluída quando você abrir o link, que vale por 3 horas." };
  }

  await limparSessao();
  redirect("/conta-excluida");
}
