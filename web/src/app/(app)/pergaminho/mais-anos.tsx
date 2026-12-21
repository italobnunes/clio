"use client";

import { useState, useTransition } from "react";
import { Button } from "@/components/ui/button";
import type { TipoObra } from "@/lib/obras";
import type { Pergaminho } from "@/lib/tempo";
import { carregarAno } from "./acoes";
import { AnoPergaminho } from "./ano";

/**
 * Carregamento incremental por ano: cada clique traz o próximo ano com conclusões, abaixo dos
 * que já estão na tela. O foco vai para o título do ano novo, para leitores de tela.
 */
export function MaisAnos({ anos, acervo }: { anos: number[]; acervo: TipoObra | null }) {
  const [carregados, setCarregados] = useState<Pergaminho[]>([]);
  const [erro, setErro] = useState(false);
  const [pendente, iniciar] = useTransition();
  const proximo = anos[carregados.length];

  function carregar() {
    if (proximo === undefined) return;
    setErro(false);
    iniciar(async () => {
      const ano = await carregarAno(proximo, acervo);
      if (!ano) {
        setErro(true);
        return;
      }
      setCarregados((atuais) => [...atuais, ano]);
      requestAnimationFrame(() => document.getElementById(`pergaminho-${proximo}`)?.focus());
    });
  }

  return (
    <>
      {carregados.map((p) => (
        <AnoPergaminho key={p.ano} ano={Number(p.ano)} entradas={p.entradas} />
      ))}
      {proximo !== undefined && (
        <div className="flex flex-col items-center gap-2">
          <Button type="button" variant="outline" onClick={carregar} disabled={pendente}>
            {pendente ? "Desenrolando…" : `Continuar para ${proximo}`}
          </Button>
          {erro && (
            <p role="alert" className="text-sm text-danger">
              Não foi possível carregar {proximo}. Tente de novo.
            </p>
          )}
        </div>
      )}
    </>
  );
}
