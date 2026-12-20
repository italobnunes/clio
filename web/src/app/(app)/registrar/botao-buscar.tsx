"use client";

import { useBuscaGlobal } from "@/components/busca-global";
import { Icones } from "@/components/icones";
import { Button } from "@/components/ui/button";

export function BotaoBuscarObra() {
  const { abrir } = useBuscaGlobal();
  return (
    <Button size="lg" onClick={abrir}>
      <Icones.buscar aria-hidden />
      Buscar uma obra
    </Button>
  );
}
