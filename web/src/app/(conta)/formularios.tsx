"use client";

import Link from "next/link";
import Script from "next/script";
import { useActionState, useCallback, useEffect, useRef, useState, useTransition } from "react";
import { useRouter } from "next/navigation";
import {
  Aviso,
  BotaoEnviar,
  Caixa,
  Campo,
  estadoInicial,
  type EstadoFormulario,
} from "@/components/formulario";
import {
  cadastrar,
  entrar,
  entrarComGoogle,
  esqueciSenha,
  redefinirSenha,
  reenviarConfirmacao,
  solicitarLink,
  usarLinkDoEmail,
} from "./acoes";

const linkClasse = "text-accent-text underline-offset-4 hover:underline";

function LinksTermos() {
  return (
    <>
      Li e aceito os{" "}
      <Link href="/termos" className={linkClasse}>
        termos de uso
      </Link>{" "}
      e a{" "}
      <Link href="/privacidade" className={linkClasse}>
        política de privacidade
      </Link>
      .
    </>
  );
}

export function FormularioEntrar({ destino, aviso }: { destino: string; aviso?: EstadoFormulario }) {
  const [estado, acao] = useActionState(entrar, aviso ?? estadoInicial);
  const [modoLink, setModoLink] = useState(false);

  if (modoLink) {
    return <FormularioLink aoVoltar={() => setModoLink(false)} />;
  }

  return (
    <form action={acao} className="flex flex-col gap-4" noValidate>
      <Aviso estado={estado} />
      <input type="hidden" name="destino" value={destino} />
      <Campo nome="email" rotulo="E-mail" tipo="email" autoComplete="email" estado={estado} />
      <Campo nome="senha" rotulo="Senha" tipo="password" autoComplete="current-password" estado={estado} />
      <div className="flex justify-end text-sm">
        <Link href="/recuperar-senha" className={linkClasse}>
          Esqueci minha senha
        </Link>
      </div>
      <BotaoEnviar pendente="Entrando…">Entrar</BotaoEnviar>
      <button
        type="button"
        onClick={() => setModoLink(true)}
        className="rounded-md border border-border px-4 py-2.5 text-sm text-text transition-colors hover:bg-surface-raised"
      >
        Receber um link de acesso por e-mail
      </button>
    </form>
  );
}

function FormularioLink({ aoVoltar }: { aoVoltar: () => void }) {
  const [estado, acao] = useActionState(solicitarLink, estadoInicial);
  return (
    <form action={acao} className="flex flex-col gap-4" noValidate>
      <p className="text-sm text-text-secondary">
        Enviaremos um link que abre sua sessão sem senha. Ele vale por 15 minutos e funciona uma única vez.
      </p>
      <Aviso estado={estado} />
      <Campo nome="email" rotulo="E-mail" tipo="email" autoComplete="email" estado={estado} />
      <BotaoEnviar pendente="Enviando…">Enviar link</BotaoEnviar>
      <button type="button" onClick={aoVoltar} className={`text-sm ${linkClasse}`}>
        Voltar e entrar com senha
      </button>
    </form>
  );
}

export function FormularioCadastro() {
  const [estado, acao] = useActionState(cadastrar, estadoInicial);
  return (
    <form action={acao} className="flex flex-col gap-4" noValidate>
      <Aviso estado={estado} />
      <Campo nome="nomeExibicao" rotulo="Como quer ser chamado" autoComplete="nickname" estado={estado} />
      <Campo nome="email" rotulo="E-mail" tipo="email" autoComplete="email" estado={estado} />
      <Campo
        nome="senha"
        rotulo="Senha"
        tipo="password"
        autoComplete="new-password"
        dica="Pelo menos 10 caracteres. Uma frase fácil de lembrar funciona bem."
        estado={estado}
      />
      <Caixa nome="declaraMaiorDe16" estado={estado}>
        Tenho 16 anos ou mais.
      </Caixa>
      <Caixa nome="aceitaTermos" estado={estado}>
        <LinksTermos />
      </Caixa>
      <BotaoEnviar pendente="Criando conta…">Criar conta</BotaoEnviar>
    </form>
  );
}

export function FormularioReenviarConfirmacao() {
  const [estado, acao] = useActionState(reenviarConfirmacao, estadoInicial);
  return (
    <form action={acao} className="flex flex-col gap-4" noValidate>
      <Aviso estado={estado} />
      <Campo nome="email" rotulo="E-mail do cadastro" tipo="email" autoComplete="email" estado={estado} />
      <BotaoEnviar pendente="Enviando…">Reenviar e-mail de confirmação</BotaoEnviar>
    </form>
  );
}

export function FormularioRecuperarSenha() {
  const [estado, acao] = useActionState(esqueciSenha, estadoInicial);
  return (
    <form action={acao} className="flex flex-col gap-4" noValidate>
      <Aviso estado={estado} />
      <Campo nome="email" rotulo="E-mail" tipo="email" autoComplete="email" estado={estado} />
      <BotaoEnviar pendente="Enviando…">Enviar instruções</BotaoEnviar>
    </form>
  );
}

export function FormularioRedefinirSenha({ u, t }: { u: string; t: string }) {
  const [estado, acao] = useActionState(redefinirSenha, estadoInicial);
  return (
    <form action={acao} className="flex flex-col gap-4" noValidate>
      <Aviso estado={estado} />
      <input type="hidden" name="u" value={u} />
      <input type="hidden" name="t" value={t} />
      <Campo
        nome="novaSenha"
        rotulo="Nova senha"
        tipo="password"
        autoComplete="new-password"
        dica="Pelo menos 10 caracteres. Ao salvar, todas as sessões abertas serão encerradas."
        estado={estado}
      />
      <Campo nome="confirmacao" rotulo="Repita a nova senha" tipo="password" autoComplete="new-password" estado={estado} />
      <BotaoEnviar pendente="Salvando…">Salvar nova senha</BotaoEnviar>
    </form>
  );
}

export function FormularioLinkDoEmail({
  tipo,
  u,
  t,
  rotulo,
}: {
  tipo: "confirmacao" | "acesso";
  u: string;
  t: string;
  rotulo: string;
}) {
  const [estado, acao] = useActionState(usarLinkDoEmail, estadoInicial);
  return (
    <form action={acao} className="flex flex-col gap-4">
      <Aviso estado={estado} />
      <input type="hidden" name="tipo" value={tipo} />
      <input type="hidden" name="u" value={u} />
      <input type="hidden" name="t" value={t} />
      {estado.mensagem ? (
        <Link href={tipo === "confirmacao" ? "/verifique-seu-email" : "/entrar"} className={`text-center text-sm ${linkClasse}`}>
          {tipo === "confirmacao" ? "Pedir um novo link de confirmação" : "Voltar para a entrada"}
        </Link>
      ) : (
        <BotaoEnviar pendente="Abrindo…">{rotulo}</BotaoEnviar>
      )}
    </form>
  );
}

// ---------- Google (Google Identity Services) ----------

type CredencialGoogle = { credential: string };
type GoogleId = {
  accounts: {
    id: {
      initialize(opcoes: { client_id: string; callback: (r: CredencialGoogle) => void; ux_mode?: string }): void;
      renderButton(elemento: HTMLElement, opcoes: Record<string, unknown>): void;
    };
  };
};

export function BotaoGoogle({ clientId }: { clientId: string }) {
  const router = useRouter();
  const alvo = useRef<HTMLDivElement>(null);
  const [scriptPronto, setScriptPronto] = useState(false);
  const [credencial, setCredencial] = useState<string | null>(null);
  const [erro, setErro] = useState<string | null>(null);
  const [pendente, iniciar] = useTransition();

  const enviar = useCallback(
    (token: string, maior: boolean, termos: boolean) =>
      iniciar(async () => {
        const r = await entrarComGoogle(token, maior, termos);
        if (r.ok) {
          router.push("/");
          router.refresh();
        } else if (r.precisaTermos) {
          setCredencial(token);
          setErro(null);
        } else {
          setErro(r.mensagem);
        }
      }),
    [router],
  );

  useEffect(() => {
    const google = (window as unknown as { google?: GoogleId }).google;
    if (!scriptPronto || !google || !alvo.current) return;
    google.accounts.id.initialize({ client_id: clientId, callback: (r) => enviar(r.credential, false, false) });
    google.accounts.id.renderButton(alvo.current, {
      theme: "outline",
      size: "large",
      text: "continue_with",
      shape: "rectangular",
      locale: "pt-BR",
      width: 320,
    });
  }, [scriptPronto, clientId, enviar]);

  return (
    <div className="flex flex-col items-center gap-3">
      <Script src="https://accounts.google.com/gsi/client" strategy="afterInteractive" onReady={() => setScriptPronto(true)} />
      {credencial ? (
        <form
          className="flex w-full flex-col gap-3 rounded-md border border-border p-4"
          onSubmit={(e) => {
            e.preventDefault();
            const dados = new FormData(e.currentTarget);
            enviar(credencial, dados.get("maior") === "on", dados.get("termos") === "on");
          }}
        >
          <p className="text-sm text-text">Falta pouco para criar sua conta com o Google:</p>
          <label className="flex items-start gap-3 text-sm text-text-secondary">
            <input type="checkbox" name="maior" required className="mt-0.5 size-4 accent-[var(--accent)]" />
            Tenho 16 anos ou mais.
          </label>
          <label className="flex items-start gap-3 text-sm text-text-secondary">
            <input type="checkbox" name="termos" required className="mt-0.5 size-4 accent-[var(--accent)]" />
            <span>
              <LinksTermos />
            </span>
          </label>
          <button
            type="submit"
            disabled={pendente}
            className="rounded-md bg-accent px-4 py-2.5 font-medium text-on-accent hover:bg-accent-hover disabled:opacity-70"
          >
            {pendente ? "Criando conta…" : "Criar conta"}
          </button>
        </form>
      ) : (
        <div ref={alvo} className="min-h-11" aria-busy={pendente} />
      )}
      {erro && (
        <p role="alert" className="text-sm text-danger">
          {erro}
        </p>
      )}
    </div>
  );
}
