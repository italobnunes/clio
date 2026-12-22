"use client";

import { useFormStatus } from "react-dom";
import { Icones } from "@/components/icones";
import { Button } from "@/components/ui/button";
import { limparAparelho } from "@/lib/limpar-aparelho";
import { sair } from "../../(conta)/acoes";
import { sincronizarFila } from "../_biblioteca/sincronizar";

/** Sair: envia o que estava na fila offline, apaga do aparelho os dados da conta e encerra a sessão. */
export function BotaoSair() {
  return (
    <form
      action={async () => {
        await limparAparelho(sincronizarFila);
        await sair();
      }}
    >
      <Enviar />
    </form>
  );
}

function Enviar() {
  const { pending } = useFormStatus();
  return (
    <Button type="submit" variant="ghost" className="w-full sm:w-auto" disabled={pending} aria-disabled={pending}>
      <Icones.sair aria-hidden />
      {pending ? "Saindo…" : "Sair"}
    </Button>
  );
}
