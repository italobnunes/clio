"use client";

import { useEffect, useId, useRef, useState, type KeyboardEvent, type PointerEvent } from "react";
import { formatarMomento, formatarValor, numero, type ModoProgresso, type PontoRitmo } from "@/lib/biblioteca";

const ALTURA = 180;
const MARGEM = { topo: 16, direita: 56, base: 24, esquerda: 8 };

const DIA = new Intl.DateTimeFormat("pt-BR", { day: "numeric", month: "short" });
const HORA = new Intl.DateTimeFormat("pt-BR", { hour: "2-digit", minute: "2-digit" });

/**
 * Gráfico de ritmo do ciclo atual (docs/03 §2.5): a posição ao longo do tempo, numa série só.
 * Linha de 2px no dourado do Clio com área de 10%; o total é a linha de referência tracejada.
 * Crosshair com tooltip no ponteiro e nas setas do teclado; a tabela é a leitura alternativa.
 */
export function GraficoRitmo({ pontos, modo, total }: { pontos: PontoRitmo[]; modo: ModoProgresso; total: number | null }) {
  const id = useId();
  const svgRef = useRef<SVGSVGElement>(null);
  const caixaRef = useRef<HTMLDivElement>(null);
  const [ativo, setAtivo] = useState<number | null>(null);
  // Desenha na largura real: textos e traços ficam no tamanho certo em qualquer tela.
  const [LARGURA, setLargura] = useState(320);
  useEffect(() => {
    const caixa = caixaRef.current;
    if (!caixa) return;
    const observador = new ResizeObserver(([entrada]) => setLargura(Math.max(240, Math.round(entrada.contentRect.width))));
    observador.observe(caixa);
    return () => observador.disconnect();
  }, []);

  const dados = pontos
    .filter((p) => p.modo === modo)
    .map((p) => ({ t: new Date(p.em).getTime(), valor: numero(p.valor) ?? 0, delta: numero(p.delta), em: p.em }));
  if (dados.length < 2) return null;

  const t0 = dados[0].t;
  const t1 = dados[dados.length - 1].t;
  const maximo = Math.max(total ?? 0, ...dados.map((d) => d.valor), 1);
  const largura = LARGURA - MARGEM.esquerda - MARGEM.direita;
  const altura = ALTURA - MARGEM.topo - MARGEM.base;
  const x = (t: number) => MARGEM.esquerda + (t1 === t0 ? largura : ((t - t0) / (t1 - t0)) * largura);
  const y = (v: number) => MARGEM.topo + altura - (v / maximo) * altura;

  const linha = dados.map((d, i) => `${i === 0 ? "M" : "L"}${x(d.t).toFixed(1)},${y(d.valor).toFixed(1)}`).join(" ");
  const area = `${linha} L${x(t1).toFixed(1)},${y(0)} L${x(t0).toFixed(1)},${y(0)} Z`;
  const ultimo = dados[dados.length - 1];
  // Tudo no mesmo dia: o eixo mostra as horas.
  const rotuloEixo = DIA.format(t0) === DIA.format(t1) ? HORA : DIA;
  const selecionado = ativo === null ? null : dados[ativo];

  function maisProximo(evento: PointerEvent<SVGSVGElement>) {
    const caixa = svgRef.current?.getBoundingClientRect();
    if (!caixa) return;
    const px = ((evento.clientX - caixa.left) / caixa.width) * LARGURA;
    let melhor = 0;
    dados.forEach((d, i) => {
      if (Math.abs(x(d.t) - px) < Math.abs(x(dados[melhor].t) - px)) melhor = i;
    });
    setAtivo(melhor);
  }

  function teclado(evento: KeyboardEvent<SVGSVGElement>) {
    const atual = ativo ?? dados.length - 1;
    if (evento.key === "ArrowLeft") setAtivo(Math.max(0, atual - 1));
    else if (evento.key === "ArrowRight") setAtivo(Math.min(dados.length - 1, atual + 1));
    else if (evento.key === "Home") setAtivo(0);
    else if (evento.key === "End") setAtivo(dados.length - 1);
    else if (evento.key === "Escape") setAtivo(null);
    else return;
    evento.preventDefault();
  }

  return (
    <figure className="flex min-w-0 flex-col gap-2">
      <figcaption id={`${id}-titulo`} className="text-sm font-medium text-text">
        Ritmo
      </figcaption>
      <div ref={caixaRef} className="relative w-full min-w-0 overflow-hidden">
        <svg
          ref={svgRef}
          width={LARGURA}
          height={ALTURA}
          className="block touch-pan-y overflow-visible rounded outline-none focus-visible:ring-2 focus-visible:ring-accent/60"
          role="img"
          tabIndex={0}
          aria-labelledby={`${id}-titulo`}
          aria-describedby={`${id}-dica`}
          onPointerMove={maisProximo}
          onPointerDown={maisProximo}
          onPointerLeave={() => setAtivo(null)}
          onKeyDown={teclado}
          onBlur={() => setAtivo(null)}
        >
          {/* Base e total: hairlines recessivas; o total é referência tracejada com nome e número. */}
          <line x1={MARGEM.esquerda} x2={LARGURA - MARGEM.direita} y1={y(0)} y2={y(0)} className="stroke-border" strokeWidth={1} />
          {total !== null && (
            <g>
              <line
                x1={MARGEM.esquerda}
                x2={LARGURA - MARGEM.direita}
                y1={y(total)}
                y2={y(total)}
                className="stroke-text-secondary"
                strokeWidth={1.5}
                strokeDasharray="6 4"
              />
              <text x={LARGURA - MARGEM.direita + 6} y={y(total)} dominantBaseline="middle" className="fill-text-secondary text-[11px]">
                fim
              </text>
            </g>
          )}

          <path d={area} className="fill-accent" fillOpacity={0.1} />
          <path d={linha} fill="none" className="stroke-accent" strokeWidth={2} strokeLinejoin="round" strokeLinecap="round" />

          {/* Rótulo direto só no fim da linha. */}
          <circle cx={x(ultimo.t)} cy={y(ultimo.valor)} r={4} className="fill-accent stroke-surface" strokeWidth={2} />
          {ultimo.valor !== total && (
            <text x={LARGURA - MARGEM.direita + 6} y={y(ultimo.valor)} dominantBaseline="middle" className="fill-text text-[11px]">
              {formatarValor(modo, ultimo.valor, true)}
            </text>
          )}

          <text x={MARGEM.esquerda} y={ALTURA - 4} className="fill-text-tertiary text-[11px]">
            {rotuloEixo.format(t0)}
          </text>
          <text x={LARGURA - MARGEM.direita} y={ALTURA - 4} textAnchor="end" className="fill-text-tertiary text-[11px]">
            {rotuloEixo.format(t1)}
          </text>

          {selecionado && (
            <g aria-hidden>
              <line
                x1={x(selecionado.t)}
                x2={x(selecionado.t)}
                y1={MARGEM.topo}
                y2={y(0)}
                className="stroke-text-tertiary"
                strokeWidth={1}
              />
              <circle cx={x(selecionado.t)} cy={y(selecionado.valor)} r={5} className="fill-accent stroke-surface" strokeWidth={2} />
            </g>
          )}
        </svg>

        {selecionado && (
          <div
            role="status"
            className="pointer-events-none absolute top-0 rounded-md border border-border bg-surface-raised px-3 py-2 text-xs shadow-sm"
            style={
              x(selecionado.t) > LARGURA / 2
                ? { right: `${(1 - x(selecionado.t) / LARGURA) * 100}%`, marginRight: 8 }
                : { left: `${(x(selecionado.t) / LARGURA) * 100}%`, marginLeft: 8 }
            }
          >
            <p className="text-text-secondary">{formatarMomento(selecionado.em)}</p>
            <p className="flex items-center gap-1.5 text-text">
              <span aria-hidden className="inline-block h-0.5 w-3 rounded bg-accent" />
              {formatarValor(modo, selecionado.valor)}
              {selecionado.delta !== null && selecionado.delta !== 0 && (
                <span className="text-text-secondary">
                  ({selecionado.delta > 0 ? "+" : ""}
                  {selecionado.delta})
                </span>
              )}
            </p>
          </div>
        )}
      </div>
      <p id={`${id}-dica`} className="sr-only">
        Use as setas para percorrer as atualizações.
      </p>

      <details className="text-sm">
        <summary className="cursor-pointer rounded text-text-secondary outline-none hover:text-text focus-visible:ring-2 focus-visible:ring-accent/60">
          Ver como tabela
        </summary>
        <table className="mt-2 w-full text-left">
          <thead className="text-text-secondary">
            <tr>
              <th scope="col" className="py-1 font-normal">Quando</th>
              <th scope="col" className="py-1 font-normal">Onde parou</th>
              <th scope="col" className="py-1 text-right font-normal">Andou</th>
            </tr>
          </thead>
          <tbody className="text-text">
            {dados.map((d) => (
              <tr key={d.em} className="border-t border-border">
                <td className="py-1">{formatarMomento(d.em)}</td>
                <td className="py-1">{formatarValor(modo, d.valor)}</td>
                <td className="py-1 text-right tabular-nums">
                  {d.delta === null ? "–" : `${d.delta > 0 ? "+" : ""}${d.delta}`}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </details>
    </figure>
  );
}
