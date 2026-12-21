"use client";

import Link from "next/link";
import { useActionState } from "react";
import { useFormStatus } from "react-dom";
import { Aviso, estadoInicial } from "@/components/formulario";
import { Button } from "@/components/ui/button";
import { confirmarExclusao } from "../acoes";

export function FormularioConfirmarExclusao({ u, t }: { u: string; t: string }) {
  const [estado, acao] = useActionState(confirmarExclusao, estadoInicial);
  return (
    <form action={acao} className="flex flex-col gap-4">
      <input type="hidden" name="u" value={u} />
      <input type="hidden" name="t" value={t} />
      <p className="text-sm text-text-secondary">
        Você sai de todos os aparelhos agora, e seus dados pessoais são apagados em seguida: biblioteca, ciclos, anotações, metas,
        avatar e preferências. Obras que você cadastrou e que já foram aprovadas continuam no catálogo, sem o seu nome.
      </p>
      <Aviso estado={estado} />
      <BotaoConfirmar />
      <Link href="/" className="text-center text-sm text-accent-text underline-offset-4 hover:underline">
        Mudei de ideia, voltar ao Clio
      </Link>
    </form>
  );
}

function BotaoConfirmar() {
  const { pending } = useFormStatus();
  return (
    <Button type="submit" variant="destructive" disabled={pending} aria-disabled={pending}>
      {pending ? "Excluindo…" : "Excluir minha conta para sempre"}
    </Button>
  );
}
