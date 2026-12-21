"use server";

import { redirect } from "next/navigation";
import { apiDaRequisicao, type ProblemaDaApi } from "@/lib/api/client";
import type { components } from "@/lib/api/schema";
import type { ObraResumo } from "@/lib/obras";
import { definirCapa } from "../../_imagens/acoes";

type Cadastro = components["schemas"]["CadastroObraRequisicao"];

export type EstadoCadastroObra = {
  mensagem?: string;
  campos?: Record<string, string[]>;
  /** Obras parecidas (título e ano): quem cadastra confirma que não é nenhuma delas. */
  semelhantes?: ObraResumo[];
  /** O ISBN já é de outra obra: não dá para cadastrar de novo. */
  duplicada?: { obras: ObraResumo[] };
  /** Muda a cada envio, para o formulário reagir mesmo com o mesmo resultado. */
  envio?: number;
};

type ProblemaObra = ProblemaDaApi & { obras?: ObraResumo[] };

/**
 * Cadastro manual de obra (docs/04 §6). O formulário monta o corpo em JSON num campo
 * oculto, porque créditos, gêneros e temporadas são listas de tamanho variável.
 */
export async function cadastrarObra(_anterior: EstadoCadastroObra, formulario: FormData): Promise<EstadoCadastroObra> {
  const envio = Date.now();
  let corpo: Cadastro;
  try {
    corpo = JSON.parse(String(formulario.get("dados") ?? "")) as Cadastro;
  } catch {
    return { mensagem: "Não foi possível ler o formulário. Recarregue a página e tente de novo.", envio };
  }
  corpo.ignorarSemelhantes = formulario.get("ignorarSemelhantes") === "sim";

  const api = await apiDaRequisicao();
  const resposta = await api.POST("/v1/obras", { body: corpo }).catch(() => null);
  if (!resposta) {
    return { mensagem: "Não foi possível falar com o servidor agora. Tente novamente em instantes.", envio };
  }

  if (resposta.data) {
    const id = resposta.data.id;
    const capaEnvioId = String(formulario.get("capaEnvioId") ?? "");
    if (capaEnvioId) {
      // A obra já existe: se a capa falhar, a página da obra avisa e oferece tentar de novo.
      const capa = await definirCapa(id, capaEnvioId);
      if (!capa.ok) redirect(`/obras/${id}?capa=erro`);
    }
    redirect(`/obras/${id}`);
  }

  const problema = (resposta.error ?? {}) as ProblemaObra;
  switch (resposta.response.status) {
    case 400:
      return { mensagem: problema.title ?? "Confira os dados da obra.", campos: problema.errors, envio };
    case 409:
      return problema.codigo === "obra_duplicada"
        ? { duplicada: { obras: problema.obras ?? [] }, envio }
        : { semelhantes: problema.obras ?? [], envio };
    case 401:
      redirect("/entrar?destino=%2Fobras%2Fnova");
    default:
      return { mensagem: "Algo deu errado ao cadastrar. Tente novamente.", envio };
  }
}
