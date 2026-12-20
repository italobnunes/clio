/** Peças comuns às telas de conta. */
export function TituloConta({ titulo, subtitulo }: { titulo: string; subtitulo?: string }) {
  return (
    <div className="mb-6 flex flex-col gap-1.5">
      <h1 className="font-literaria text-3xl text-text">{titulo}</h1>
      {subtitulo && <p className="text-sm text-text-secondary">{subtitulo}</p>}
    </div>
  );
}

export function Separador({ children }: { children: React.ReactNode }) {
  return (
    <div className="my-6 flex items-center gap-3 text-xs uppercase tracking-wider text-text-tertiary">
      <span className="h-px flex-1 bg-border" />
      {children}
      <span className="h-px flex-1 bg-border" />
    </div>
  );
}

export function EsqueletoFormulario() {
  return (
    <div className="flex flex-col gap-4" aria-hidden>
      {[0, 1, 2].map((i) => (
        <div key={i} className="h-11 animate-pulse rounded-md bg-surface-raised" />
      ))}
    </div>
  );
}
