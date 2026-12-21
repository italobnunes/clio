"use client";

import Link from "next/link";
import { useActionState } from "react";
import { Aviso, BotaoEnviar, estadoInicial } from "@/components/formulario";
import { confirmarNovoEmail } from "../acoes";

export function FormularioNovoEmail({ u, e, t }: { u: string; e: string; t: string }) {
  const [estado, acao] = useActionState(confirmarNovoEmail, estadoInicial);
  return (
    <form action={acao} className="flex flex-col gap-4">
      <Aviso estado={estado} />
      <input type="hidden" name="u" value={u} />
      <input type="hidden" name="e" value={e} />
      <input type="hidden" name="t" value={t} />
      {estado.mensagem ? (
        <Link href="/" className="text-center text-sm text-accent-text underline-offset-4 hover:underline">
          Ir para o Clio
        </Link>
      ) : (
        <>
          <p className="text-sm text-text-secondary">
            Novo e-mail: <strong className="font-medium text-text break-all">{e}</strong>
          </p>
          <BotaoEnviar pendente="Confirmando…">Confirmar troca</BotaoEnviar>
        </>
      )}
    </form>
  );
}
