import Link from "next/link";
import { Icones } from "@/components/icones";
import { Button } from "@/components/ui/button";

export default function NaoEncontrado() {
  return (
    <main className="flex flex-1 flex-col items-center justify-center gap-4 px-6 py-20 text-center">
      <span className="flex size-16 items-center justify-center rounded-full border border-accent/50 text-accent-text">
        <Icones.naoEncontrado aria-hidden className="size-7" strokeWidth={1.5} />
      </span>
      <h1 className="font-literaria text-3xl text-text">Este rolo não está no acervo</h1>
      <p className="max-w-sm text-sm text-text-secondary">A página que você procurou não existe ou mudou de lugar.</p>
      <Button asChild>
        <Link href="/">Voltar para a biblioteca</Link>
      </Button>
    </main>
  );
}
