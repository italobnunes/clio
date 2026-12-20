"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { Icones, type NomeIcone } from "@/components/icones";
import { cn } from "@/lib/utils";

/**
 * Abas do app (docs/03 §1). O Fórum só aparece quando existir (fase 3): nada de
 * "em breve" ocupando espaço. O aria-label usa sempre o nome funcional.
 */
type Aba = { href: string; rotulo: string; icone: NomeIcone; destaque?: boolean };

const ABAS: Aba[] = [
  { href: "/", rotulo: "Biblioteca", icone: "biblioteca" },
  { href: "/catalogo", rotulo: "Catálogo", icone: "catalogo" },
  { href: "/registrar", rotulo: "Registrar", icone: "registrar", destaque: true },
  { href: "/perfil", rotulo: "Perfil", icone: "perfil" },
];

function estaAtiva(caminho: string, href: string) {
  if (href === "/") return caminho === "/";
  if (href === "/perfil") return caminho === "/perfil" || caminho.startsWith("/configuracoes");
  return caminho === href || caminho.startsWith(`${href}/`);
}

/** Barra lateral (desktop). */
export function NavegacaoLateral() {
  const caminho = usePathname();
  return (
    <nav aria-label="Principal" className="flex flex-col gap-1">
      {ABAS.map((aba) => {
        const ativa = estaAtiva(caminho, aba.href);
        const Icone = Icones[aba.icone];
        return (
          <Link
            key={aba.href}
            href={aba.href}
            aria-current={ativa ? "page" : undefined}
            className={cn(
              "flex h-10 items-center gap-3 rounded-md px-3 text-sm transition-colors",
              ativa
                ? "bg-surface-raised font-medium text-text"
                : "text-text-secondary hover:bg-surface-raised/60 hover:text-text",
            )}
          >
            <Icone aria-hidden className={cn("size-5", ativa && "text-accent-text")} />
            {aba.rotulo}
          </Link>
        );
      })}
    </nav>
  );
}

/** Barra inferior (mobile), com ＋ Registrar ao centro. */
export function NavegacaoInferior() {
  const caminho = usePathname();
  return (
    <nav
      aria-label="Principal"
      className="fixed inset-x-0 bottom-0 z-40 border-t border-border bg-surface pb-[env(safe-area-inset-bottom)] lg:hidden"
    >
      <ul className="mx-auto grid max-w-md grid-cols-4">
        {ABAS.map((aba) => {
          const ativa = estaAtiva(caminho, aba.href);
          const Icone = Icones[aba.icone];
          return (
            <li key={aba.href}>
              <Link
                href={aba.href}
                aria-current={ativa ? "page" : undefined}
                className={cn(
                  "flex h-16 flex-col items-center justify-center gap-1 text-xs transition-colors",
                  ativa ? "text-text" : "text-text-secondary hover:text-text",
                )}
              >
                {aba.destaque ? (
                  <span className="flex size-9 items-center justify-center rounded-full bg-accent text-on-accent">
                    <Icone aria-hidden className="size-5" />
                  </span>
                ) : (
                  <Icone aria-hidden className={cn("size-5", ativa && "text-accent-text")} />
                )}
                <span className={cn(ativa && "font-medium")}>{aba.rotulo}</span>
              </Link>
            </li>
          );
        })}
      </ul>
    </nav>
  );
}
