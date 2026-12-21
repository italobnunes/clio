"use client";

import { useRouter } from "next/navigation";
import { useActionState, useEffect, useState, useTransition } from "react";
import { useFormStatus } from "react-dom";
import { Aviso, Campo } from "@/components/formulario";
import { Icones } from "@/components/icones";
import { Button } from "@/components/ui/button";
import {
  Dialog,
  DialogClose,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
  DialogTrigger,
} from "@/components/ui/dialog";
import { excluirConta, pedirExportacao } from "./acoes-conta";

/** A exportação mais recente, já com datas e tamanho em texto (formatados no servidor, no fuso da pessoa). */
export type ResumoExportacao = { id: string; pronta: boolean; expirada: boolean; expiraEm: string | null; tamanho: string | null };

/** Tempo entre conferências enquanto o arquivo é preparado (o job costuma levar segundos). */
const INTERVALO_MS = 3000;
const MAXIMO_CONFERENCIAS = 20;

export function ExportarDados({ ultima }: { ultima: ResumoExportacao | null }) {
  const router = useRouter();
  const [erro, setErro] = useState<string | null>(null);
  const [pendente, iniciar] = useTransition();
  const preparando = ultima !== null && !ultima.pronta;

  // Enquanto prepara, confere de tempos em tempos. Também chega um e-mail quando fica pronto.
  useEffect(() => {
    if (!preparando) return;
    let conferencias = 0;
    const id = setInterval(() => {
      conferencias += 1;
      router.refresh();
      if (conferencias >= MAXIMO_CONFERENCIAS) clearInterval(id);
    }, INTERVALO_MS);
    return () => clearInterval(id);
  }, [preparando, router]);

  function pedir() {
    setErro(null);
    iniciar(async () => {
      const r = await pedirExportacao();
      if (r.ok) router.refresh();
      else setErro(r.mensagem);
    });
  }

  const disponivel = ultima?.pronta && !ultima.expirada;
  return (
    <div className="flex flex-col gap-3">
      <p className="text-sm text-text-secondary">
        Um arquivo ZIP com tudo o que é seu no Clio: biblioteca, ciclos, datas, notas, anotações e metas, em JSON e em planilhas
        CSV. Ele fica disponível por 7 dias e só abre com você conectado.
      </p>
      <div aria-live="polite" className="flex flex-col gap-3 sm:flex-row sm:items-center">
        {disponivel ? (
          <>
            <Button asChild>
              <a href={`/configuracoes/exportacao/${ultima.id}`} download>
                <Icones.baixar aria-hidden />
                Baixar meus dados
              </a>
            </Button>
            <span className="text-xs text-text-secondary">
              {ultima.tamanho} · disponível até {ultima.expiraEm}
            </span>
          </>
        ) : preparando ? (
          <p role="status" className="flex items-center gap-2 text-sm text-text">
            <span className="size-2 animate-pulse rounded-full bg-accent" aria-hidden />
            Preparando seu arquivo… você também recebe um e-mail quando ficar pronto.
          </p>
        ) : (
          <Button type="button" onClick={pedir} disabled={pendente}>
            {pendente ? "Pedindo…" : "Exportar meus dados"}
          </Button>
        )}
        {disponivel && (
          <Button type="button" variant="ghost" size="sm" onClick={pedir} disabled={pendente}>
            {pendente ? "Pedindo…" : "Gerar de novo"}
          </Button>
        )}
      </div>
      {ultima?.expirada && <p className="text-xs text-text-secondary">O último arquivo expirou. Peça um novo quando quiser.</p>}
      {erro && (
        <p role="alert" className="text-sm text-danger">
          {erro}
        </p>
      )}
    </div>
  );
}

/**
 * Excluir conta: confirma num diálogo. Com senha, a senha confirma e a exclusão começa na hora. Sem
 * senha, o pedido manda um link de confirmação ao e-mail da conta; nada muda até abri-lo.
 */
export function ExcluirConta({ temSenha, email }: { temSenha: boolean; email: string }) {
  const [estado, acao] = useActionState(excluirConta, {});
  const linkEnviado = estado.tipo === "sucesso";
  return (
    <div className="flex flex-col gap-3">
      <p className="text-sm text-text-secondary">
        Apaga de vez a sua conta e os seus dados pessoais: biblioteca, ciclos, anotações, metas, avatar e preferências. Não dá para
        desfazer. Se quiser guardar uma cópia, exporte seus dados antes.
      </p>
      <Dialog>
        <DialogTrigger asChild>
          <Button type="button" variant="destructive" className="self-start">
            Excluir minha conta
          </Button>
        </DialogTrigger>
        <DialogContent>
          <form action={acao} className="flex flex-col gap-4">
            <DialogHeader>
              <DialogTitle>Excluir a conta?</DialogTitle>
              <DialogDescription>
                Você sai de todos os aparelhos, e os dados são apagados em seguida. Obras que você cadastrou e que já foram aprovadas
                continuam no catálogo, sem o seu nome. Um e-mail confirma quando terminar.
              </DialogDescription>
            </DialogHeader>
            {temSenha ? (
              <Campo nome="senhaExclusao" rotulo="Sua senha" tipo="password" estado={estado} autoComplete="current-password" />
            ) : linkEnviado ? null : (
              <p className="text-sm text-text-secondary">
                Sua conta não tem senha, então a confirmação vai por e-mail: vamos enviar um link para{" "}
                <strong className="font-medium text-text break-all">{email}</strong>, e a conta só é excluída quando você abri-lo.
              </p>
            )}
            <Aviso estado={estado} />
            <DialogFooter>
              <DialogClose asChild>
                <Button type="button" variant="outline">
                  {linkEnviado ? "Fechar" : "Cancelar"}
                </Button>
              </DialogClose>
              {linkEnviado ? null : <BotaoExcluir porEmail={!temSenha} />}
            </DialogFooter>
          </form>
        </DialogContent>
      </Dialog>
    </div>
  );
}

function BotaoExcluir({ porEmail }: { porEmail: boolean }) {
  const { pending } = useFormStatus();
  const texto = porEmail ? (pending ? "Enviando…" : "Enviar link de confirmação") : pending ? "Excluindo…" : "Excluir para sempre";
  return (
    <Button type="submit" variant="destructive" disabled={pending} aria-disabled={pending}>
      {texto}
    </Button>
  );
}
