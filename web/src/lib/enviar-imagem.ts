import { pedirEnvioImagem } from "@/app/(app)/_imagens/acoes";
import { validarArquivoImagem } from "@/lib/imagens";

export type EnvioPronto = { ok: true; envioId: string } | { ok: false; mensagem: string };

/**
 * Envia a imagem direto para o armazenamento (docs/10 §3.6): a API autoriza e devolve uma URL
 * assinada; o arquivo não passa pelo servidor da web nem pela API. Falta confirmar o envio
 * com definirCapa ou definirAvatar, que conferem a imagem e geram os tamanhos.
 */
export async function enviarImagem(arquivo: File): Promise<EnvioPronto> {
  const invalido = validarArquivoImagem(arquivo);
  if (invalido) return { ok: false, mensagem: invalido };

  const envio = await pedirEnvioImagem(arquivo.type, arquivo.size, crypto.randomUUID());
  if (!envio.ok) return envio;

  const resposta = await fetch(envio.url, { method: "PUT", headers: { "Content-Type": envio.tipo }, body: arquivo }).catch(
    () => null,
  );
  if (!resposta?.ok) return { ok: false, mensagem: "Não foi possível enviar a imagem. Tente novamente." };
  return { ok: true, envioId: envio.id };
}
