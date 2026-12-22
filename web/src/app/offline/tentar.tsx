"use client";

import { Button } from "@/components/ui/button";

export function BotaoTentarDeNovo() {
  return <Button onClick={() => window.location.reload()}>Tentar de novo</Button>;
}
