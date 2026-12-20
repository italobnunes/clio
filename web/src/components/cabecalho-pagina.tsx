import type { ReactNode } from "react";

/**
 * Título temático com o descritor funcional como subtítulo (docs/03, regra de
 * nomenclatura). Ex.: "Biblioteca de Alexandria" · "Seu acervo".
 */
export function CabecalhoPagina({
  titulo,
  subtitulo,
  acoes,
}: {
  titulo: string;
  subtitulo: string;
  acoes?: ReactNode;
}) {
  return (
    <header className="flex flex-wrap items-end justify-between gap-4">
      <div className="flex flex-col gap-1">
        <h1 className="wordmark text-2xl text-text sm:text-3xl">{titulo}</h1>
        <p className="text-sm text-text-secondary">{subtitulo}</p>
      </div>
      {acoes}
    </header>
  );
}
