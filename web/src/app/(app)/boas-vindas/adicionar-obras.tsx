"use client";

import { useEffect, useId, useState, useTransition } from "react";
import { Capa } from "@/components/capa";
import { Icones } from "@/components/icones";
import { Button } from "@/components/ui/button";
import { ROTULO_TIPO, formatarAno, type Busca, type ObraExterna, type ObraResumo, type TipoObra } from "@/lib/obras";
import { adicionarMarcante, type AlvoMarcante } from "./acoes";

export const OBRAS_SUGERIDAS = 5;
const PRIMEIRO_ANO = 1930;
const ESPERA_DIGITACAO_MS = 250;

/** Um resultado da busca, do Clio ou de catálogo externo, no formato que a lista mostra. */
type Opcao = {
  chave: string;
  alvo: AlvoMarcante;
  titulo: string;
  tipo: TipoObra;
  legenda: string;
  capa: ObraResumo["capa"];
};

type Adicionada = { chave: string; titulo: string; ano: number; jaEstava: boolean };

function opcoesDa(busca: Busca): Opcao[] {
  const locais = busca.obras.map<Opcao>((o) => ({
    chave: `clio:${o.id}`,
    alvo: { obraId: o.id },
    titulo: o.titulo,
    tipo: o.tipo,
    legenda: [ROTULO_TIPO[o.tipo], o.creditoPrincipal, formatarAno(o.ano)].filter(Boolean).join(" · "),
    capa: o.capa,
  }));
  const externas = busca.externo.obras.map<Opcao>((o: ObraExterna) => ({
    chave: `${o.fonte}:${o.idExterno}`,
    alvo: { fonte: o.fonte, idExterno: o.idExterno },
    titulo: o.titulo,
    tipo: o.tipo,
    legenda: [ROTULO_TIPO[o.tipo], o.creditoPrincipal, formatarAno(o.ano)].filter(Boolean).join(" · "),
    capa: o.capa,
  }));
  return [...locais, ...externas].slice(0, 10);
}

function anoAtual() {
  return new Date().getFullYear();
}

/**
 * Onboarding, passo 1 (docs/03 §2.10): buscar e adicionar rapidamente obras que marcaram a pessoa.
 * Cada uma entra já concluída, com o ano escolhido como data aproximada.
 */
export function AdicionarObras() {
  const idCampo = useId();
  const [termo, setTermo] = useState("");
  const [resultado, setResultado] = useState<{ termo: string; opcoes: Opcao[] | null } | null>(null);
  const [aberta, setAberta] = useState<string | null>(null);
  const [adicionadas, setAdicionadas] = useState<Adicionada[]>([]);

  const termoLimpo = termo.trim();
  const buscavel = termoLimpo.length >= 2;

  useEffect(() => {
    if (!buscavel) return;
    const controle = new AbortController();
    const espera = setTimeout(async () => {
      try {
        const resposta = await fetch(`/api/busca?${new URLSearchParams({ q: termoLimpo })}`, { signal: controle.signal });
        if (!resposta.ok) throw new Error(String(resposta.status));
        const dados = (await resposta.json()) as { busca: Busca };
        setResultado({ termo: termoLimpo, opcoes: opcoesDa(dados.busca) });
      } catch {
        if (!controle.signal.aborted) setResultado({ termo: termoLimpo, opcoes: null });
      }
    }, ESPERA_DIGITACAO_MS);
    return () => {
      clearTimeout(espera);
      controle.abort();
    };
  }, [termoLimpo, buscavel]);

  const atual = buscavel && resultado?.termo === termoLimpo ? resultado : null;
  const jaAdicionadas = new Set(adicionadas.map((a) => a.chave));
  const faltam = Math.max(0, OBRAS_SUGERIDAS - adicionadas.length);

  return (
    <div className="flex flex-col gap-5">
      <div className="flex flex-col gap-2">
        <label htmlFor={idCampo} className="text-sm font-medium text-text">
          Buscar um livro, filme ou série
        </label>
        <div className="relative">
          <Icones.buscar aria-hidden className="pointer-events-none absolute top-1/2 left-3 size-4 -translate-y-1/2 text-text-tertiary" />
          <input
            id={idCampo}
            type="search"
            value={termo}
            onChange={(e) => setTermo(e.target.value)}
            placeholder="Ex.: Cem anos de solidão"
            autoComplete="off"
            className="h-11 w-full rounded-md border border-border bg-surface pr-3 pl-9 text-base text-text outline-none placeholder:text-text-tertiary focus-visible:ring-2 focus-visible:ring-accent/60 sm:text-sm"
          />
        </div>
      </div>

      <div aria-live="polite" className="flex flex-col gap-2">
        {buscavel && !atual && <p className="text-sm text-text-secondary">Buscando…</p>}
        {atual?.opcoes === null && <p className="text-sm text-danger">A busca falhou. Tente de novo em instantes.</p>}
        {atual?.opcoes?.length === 0 && (
          <p className="text-sm text-text-secondary">Nada encontrado para “{atual.termo}”. Tente o título original ou outra grafia.</p>
        )}
        {atual?.opcoes && atual.opcoes.length > 0 && (
          <ul className="flex flex-col divide-y divide-border rounded-md border border-border bg-surface">
            {atual.opcoes.map((opcao) => (
              <LinhaResultado
                key={opcao.chave}
                opcao={opcao}
                adicionada={jaAdicionadas.has(opcao.chave)}
                aberta={aberta === opcao.chave}
                abrir={() => setAberta(aberta === opcao.chave ? null : opcao.chave)}
                aoAdicionar={(nova) => {
                  setAdicionadas((lista) => [...lista, nova]);
                  setAberta(null);
                }}
              />
            ))}
          </ul>
        )}
      </div>

      <section aria-labelledby={`${idCampo}-adicionadas`} className="flex flex-col gap-2">
        <h2 id={`${idCampo}-adicionadas`} className="text-sm font-medium text-text">
          {adicionadas.length === 0
            ? `Nenhuma ainda. Sugerimos ${OBRAS_SUGERIDAS}.`
            : faltam > 0
              ? `${adicionadas.length} de ${OBRAS_SUGERIDAS}`
              : `${adicionadas.length} na sua biblioteca. Pode continuar quando quiser.`}
        </h2>
        {adicionadas.length > 0 && (
          <ul className="flex flex-col gap-1">
            {adicionadas.map((a) => (
              <li key={a.chave} className="flex items-center gap-2 text-sm text-text-secondary">
                <Icones.concluido aria-hidden className="size-4 shrink-0 text-success" />
                <span className="truncate text-text">{a.titulo}</span>
                <span className="shrink-0">· {a.jaEstava ? "já estava na biblioteca" : a.ano}</span>
              </li>
            ))}
          </ul>
        )}
      </section>
    </div>
  );
}

function LinhaResultado({
  opcao,
  adicionada,
  aberta,
  abrir,
  aoAdicionar,
}: {
  opcao: Opcao;
  adicionada: boolean;
  aberta: boolean;
  abrir: () => void;
  aoAdicionar: (a: Adicionada) => void;
}) {
  const idAno = useId();
  const [ano, setAno] = useState(anoAtual);
  const [erro, setErro] = useState<string | null>(null);
  const [salvando, iniciar] = useTransition();
  const anos = Array.from({ length: anoAtual() - PRIMEIRO_ANO + 1 }, (_, i) => anoAtual() - i);

  function confirmar() {
    setErro(null);
    iniciar(async () => {
      const resultado = await adicionarMarcante(opcao.alvo, ano, crypto.randomUUID());
      if (resultado.ok) aoAdicionar({ chave: opcao.chave, titulo: opcao.titulo, ano, jaEstava: resultado.jaEstava });
      else setErro(resultado.mensagem);
    });
  }

  return (
    <li className="flex flex-col gap-3 p-3">
      <div className="flex items-center gap-3">
        <Capa imagem={opcao.capa} tipo={opcao.tipo} sizes="2.5rem" className="w-10" />
        <div className="min-w-0 flex-1">
          <p className="truncate text-sm text-text">{opcao.titulo}</p>
          {opcao.legenda && <p className="truncate text-xs text-text-tertiary">{opcao.legenda}</p>}
        </div>
        {adicionada ? (
          <span className="flex shrink-0 items-center gap-1 text-xs text-success">
            <Icones.concluido aria-hidden className="size-4" />
            Adicionada
          </span>
        ) : (
          <Button type="button" size="sm" variant={aberta ? "ghost" : "outline"} onClick={abrir} aria-expanded={aberta} className="shrink-0">
            {aberta ? "Fechar" : "Adicionar"}
            <span className="sr-only"> {opcao.titulo}</span>
          </Button>
        )}
      </div>
      {aberta && !adicionada && (
        <div className="flex flex-wrap items-end gap-3 rounded-md bg-surface-raised p-3">
          <div className="flex flex-col gap-1">
            <label htmlFor={idAno} className="text-xs text-text-secondary">
              Terminou em que ano? (pode ser aproximado)
            </label>
            <select
              id={idAno}
              value={ano}
              onChange={(e) => setAno(Number(e.target.value))}
              autoFocus
              className="h-9 rounded-md border border-border bg-surface px-2 text-sm text-text outline-none focus-visible:ring-2 focus-visible:ring-accent/60"
            >
              {anos.map((a) => (
                <option key={a} value={a}>
                  {a}
                </option>
              ))}
            </select>
          </div>
          <Button type="button" size="sm" onClick={confirmar} disabled={salvando} aria-disabled={salvando}>
            {salvando ? "Adicionando…" : "Adicionar como concluída"}
          </Button>
          {erro && (
            <p role="alert" className="basis-full text-sm text-danger">
              {erro}
            </p>
          )}
        </div>
      )}
    </li>
  );
}
