"use server";

import { redirect } from "next/navigation";
import { apiDaRequisicao, type ProblemaDaApi } from "@/lib/api/client";
import { gravarSessao, limparSessao, tokenDeRenovacao } from "@/lib/sessao";
import type { EstadoFormulario } from "@/components/formulario";

/*
 * Server Actions dos fluxos de conta. Toda chamada passa pela API, que é quem decide;
 * aqui só se traduz a resposta para o formulário e se gravam os cookies de sessão.
 */

const ERRO_GENERICO = "Não foi possível concluir agora. Tente novamente em instantes.";

function texto(dados: FormData, campo: string) {
  const valor = dados.get(campo);
  return typeof valor === "string" ? valor : "";
}

/** Só caminhos internos, para não virar redirecionamento aberto. */
function destinoSeguro(destino: string) {
  return destino.startsWith("/") && !destino.startsWith("//") && !destino.startsWith("/\\") ? destino : "/";
}

function problema(error: unknown): ProblemaDaApi {
  return (error ?? {}) as ProblemaDaApi;
}

function falha(error: unknown, valores?: Record<string, string>, status?: number): EstadoFormulario {
  if (status === 429) {
    return { tipo: "erro", mensagem: "Muitas tentativas seguidas. Aguarde um minuto e tente de novo.", valores };
  }
  const p = problema(error);
  return { tipo: "erro", mensagem: p.title ?? ERRO_GENERICO, campos: p.errors, valores };
}

export async function entrar(_: EstadoFormulario, dados: FormData): Promise<EstadoFormulario> {
  const email = texto(dados, "email");
  const api = await apiDaRequisicao();
  const { data, error, response } = await api.POST("/v1/auth/entrar", {
    body: { email, senha: texto(dados, "senha") },
  });

  if (!data) return falha(error, { email }, response.status);

  await gravarSessao(data);
  redirect(destinoSeguro(texto(dados, "destino")));
}

export async function cadastrar(_: EstadoFormulario, dados: FormData): Promise<EstadoFormulario> {
  const valores = {
    email: texto(dados, "email"),
    nomeExibicao: texto(dados, "nomeExibicao"),
    declaraMaiorDe16: texto(dados, "declaraMaiorDe16"),
    aceitaTermos: texto(dados, "aceitaTermos"),
  };

  const api = await apiDaRequisicao();
  const { error, response } = await api.POST("/v1/auth/cadastro", {
    body: {
      email: valores.email,
      senha: texto(dados, "senha"),
      nomeExibicao: valores.nomeExibicao,
      declaraMaiorDe16: valores.declaraMaiorDe16 === "on",
      aceitaTermos: valores.aceitaTermos === "on",
    },
  });

  if (!response.ok) return falha(error, valores, response.status);

  redirect("/verifique-seu-email");
}

export async function solicitarLink(_: EstadoFormulario, dados: FormData): Promise<EstadoFormulario> {
  const email = texto(dados, "email");
  const api = await apiDaRequisicao();
  const { error, response } = await api.POST("/v1/auth/link", { body: { email } });
  if (!response.ok) return falha(error, { email }, response.status);

  return {
    tipo: "sucesso",
    mensagem: "Se houver uma conta com este e-mail, enviamos um link de acesso. Ele vale por 15 minutos.",
    valores: { email },
  };
}

export async function reenviarConfirmacao(_: EstadoFormulario, dados: FormData): Promise<EstadoFormulario> {
  const email = texto(dados, "email");
  const api = await apiDaRequisicao();
  const { error, response } = await api.POST("/v1/auth/confirmar-email/reenviar", { body: { email } });
  if (!response.ok) return falha(error, { email }, response.status);

  return {
    tipo: "sucesso",
    mensagem: "Se este e-mail tiver um cadastro aguardando confirmação, enviamos um novo link.",
    valores: { email },
  };
}

export async function esqueciSenha(_: EstadoFormulario, dados: FormData): Promise<EstadoFormulario> {
  const email = texto(dados, "email");
  const api = await apiDaRequisicao();
  const { error, response } = await api.POST("/v1/auth/senha/esqueci", { body: { email } });
  if (!response.ok) return falha(error, { email }, response.status);

  return {
    tipo: "sucesso",
    mensagem: "Se houver uma conta com este e-mail, enviamos as instruções para criar uma nova senha.",
    valores: { email },
  };
}

export async function redefinirSenha(_: EstadoFormulario, dados: FormData): Promise<EstadoFormulario> {
  const novaSenha = texto(dados, "novaSenha");
  if (novaSenha !== texto(dados, "confirmacao")) {
    return { tipo: "erro", campos: { confirmacao: ["As senhas não coincidem."] } };
  }

  const api = await apiDaRequisicao();
  const { error, response } = await api.POST("/v1/auth/senha/redefinir", {
    body: { usuarioId: texto(dados, "u"), token: texto(dados, "t"), novaSenha },
  });
  if (!response.ok) return falha(error, undefined, response.status);

  redirect("/entrar?aviso=senha-redefinida");
}

/** Confirmação de e-mail e link de acesso: o token só é gasto no clique do botão. */
export async function usarLinkDoEmail(_: EstadoFormulario, dados: FormData): Promise<EstadoFormulario> {
  const tipo = texto(dados, "tipo");
  const corpo = { usuarioId: texto(dados, "u"), token: texto(dados, "t") };
  const api = await apiDaRequisicao();

  const { data, error, response } =
    tipo === "confirmacao"
      ? await api.POST("/v1/auth/confirmar-email", { body: corpo })
      : await api.POST("/v1/auth/link/entrar", { body: corpo });

  if (!data) return falha(error, undefined, response.status);

  await gravarSessao(data);
  redirect(tipo === "confirmacao" ? "/?boas-vindas=1" : "/");
}

export type ResultadoGoogle = { ok: true } | { ok: false; precisaTermos?: boolean; mensagem: string };

export async function entrarComGoogle(
  idToken: string,
  declaraMaiorDe16: boolean,
  aceitaTermos: boolean,
): Promise<ResultadoGoogle> {
  const api = await apiDaRequisicao();
  const { data, error } = await api.POST("/v1/auth/google", {
    body: { idToken, declaraMaiorDe16, aceitaTermos },
  });

  if (!data) {
    const p = problema(error);
    return { ok: false, precisaTermos: p.codigo === "termos_necessarios", mensagem: p.title ?? ERRO_GENERICO };
  }

  await gravarSessao(data);
  return { ok: true };
}

export async function sair() {
  const token = await tokenDeRenovacao();
  if (token) {
    const api = await apiDaRequisicao();
    await api.POST("/v1/auth/sair", { body: { tokenRenovacao: token } }).catch(() => undefined);
  }
  await limparSessao();
  redirect("/entrar");
}

/** Conclui a troca de e-mail pelo link enviado ao novo endereço. Não exige sessão aberta. */
export async function confirmarNovoEmail(_: EstadoFormulario, dados: FormData): Promise<EstadoFormulario> {
  const api = await apiDaRequisicao();
  const { error, response } = await api.POST("/v1/auth/email/confirmar", {
    body: { usuarioId: texto(dados, "u"), novoEmail: texto(dados, "e"), token: texto(dados, "t") },
  });
  if (!response.ok) return falha(error, undefined, response.status);
  return { tipo: "sucesso", mensagem: "Pronto: este é o novo e-mail da sua conta. Use-o para entrar daqui em diante." };
}

/** Conclui a exclusão pedida sem senha. Se este navegador ainda tiver a sessão, ela sai junto. */
export async function confirmarExclusao(_: EstadoFormulario, dados: FormData): Promise<EstadoFormulario> {
  const api = await apiDaRequisicao();
  const { error, response } = await api.POST("/v1/auth/exclusao/confirmar", {
    body: { usuarioId: texto(dados, "u"), token: texto(dados, "t") },
  });
  if (!response.ok) return falha(error, undefined, response.status);
  await limparSessao();
  redirect("/conta-excluida");
}
