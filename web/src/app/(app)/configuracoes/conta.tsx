"use client";

import Script from "next/script";
import { useRouter } from "next/navigation";
import { useActionState, useCallback, useEffect, useRef, useState, useTransition } from "react";
import { Aviso, BotaoEnviar, CLASSE_ENTRADA, Campo, type EstadoFormulario } from "@/components/formulario";
import { Button } from "@/components/ui/button";
import { definirSenha, desvincularLogin, salvarPerfil, trocarEmail, vincularGoogle } from "./acoes-conta";

export type OpcaoFuso = { id: string; rotulo: string };

/** Nome de exibição e fuso horário (o fuso decide o que é "hoje" nas datas e na Clepsidra). */
export function FormularioPerfil({ nome, fuso, fusos }: { nome: string; fuso: string; fusos: OpcaoFuso[] }) {
  const router = useRouter();
  const [estado, acao] = useActionState(async (anterior: EstadoFormulario, dados: FormData) => {
    const resultado = await salvarPerfil(anterior, dados);
    if (resultado.tipo === "sucesso") router.refresh();
    return resultado;
  }, { valores: { nomeExibicao: nome, fusoHorario: fuso } });
  const erroFuso = estado.campos?.fusoHorario;

  return (
    <form action={acao} className="flex flex-col gap-4">
      <Campo nome="nomeExibicao" rotulo="Nome de exibição" estado={estado} autoComplete="nickname" />
      <div className="flex flex-col gap-1.5">
        <label htmlFor="fusoHorario" className="text-sm font-medium text-text">
          Fuso horário
        </label>
        <select
          id="fusoHorario"
          name="fusoHorario"
          defaultValue={estado.valores?.fusoHorario}
          aria-invalid={erroFuso ? true : undefined}
          aria-describedby={erroFuso ? "fusoHorario-erro fusoHorario-dica" : "fusoHorario-dica"}
          className={CLASSE_ENTRADA}
        >
          {fusos.map((f) => (
            <option key={f.id} value={f.id}>
              {f.rotulo}
            </option>
          ))}
        </select>
        <p id="fusoHorario-dica" className="text-xs text-text-secondary">
          Define o que conta como &ldquo;hoje&rdquo; ao registrar datas e no ano da Clepsidra.
        </p>
        {erroFuso && (
          <p id="fusoHorario-erro" className="text-sm text-danger">
            {erroFuso.join(" ")}
          </p>
        )}
      </div>
      <Aviso estado={estado} />
      <div>
        <BotaoEnviar pendente="Salvando…">Salvar perfil</BotaoEnviar>
      </div>
    </form>
  );
}

export function FormularioEmail({ email, temSenha }: { email: string; temSenha: boolean }) {
  const [estado, acao] = useActionState(trocarEmail, {});
  return (
    <form action={acao} className="flex flex-col gap-4">
      <p className="text-sm text-text-secondary">
        E-mail atual: <strong className="font-medium break-all text-text">{email}</strong>
      </p>
      <Campo
        nome="novoEmail"
        rotulo="Novo e-mail"
        tipo="email"
        estado={estado}
        autoComplete="email"
        dica="Enviamos um link de confirmação para o novo endereço e um aviso para o atual."
      />
      {temSenha && <Campo nome="senhaEmail" rotulo="Sua senha" tipo="password" estado={estado} autoComplete="current-password" />}
      <Aviso estado={estado} />
      <div>
        <BotaoEnviar pendente="Enviando…">Trocar e-mail</BotaoEnviar>
      </div>
    </form>
  );
}

export function FormularioSenha({ temSenha }: { temSenha: boolean }) {
  const [estado, acao] = useActionState(definirSenha, {});
  return (
    <form action={acao} className="flex flex-col gap-4">
      {!temSenha && (
        <p className="text-sm text-text-secondary">
          Sua conta ainda não tem senha: você entra pelo link no e-mail ou pelo Google. Crie uma, se quiser entrar também com ela.
        </p>
      )}
      {temSenha && <Campo nome="senhaAtual" rotulo="Senha atual" tipo="password" estado={estado} autoComplete="current-password" />}
      <Campo
        nome="novaSenha"
        rotulo={temSenha ? "Nova senha" : "Senha"}
        tipo="password"
        estado={estado}
        autoComplete="new-password"
        dica="Pelo menos 10 caracteres. Ao salvar, as sessões em outros aparelhos são encerradas."
      />
      <Aviso estado={estado} />
      <div>
        <BotaoEnviar pendente="Salvando…">{temSenha ? "Trocar senha" : "Criar senha"}</BotaoEnviar>
      </div>
    </form>
  );
}

// ---------- Logins vinculados ----------

type GoogleId = {
  accounts: {
    id: {
      initialize(opcoes: { client_id: string; callback: (r: { credential: string }) => void }): void;
      renderButton(elemento: HTMLElement, opcoes: Record<string, unknown>): void;
    };
  };
};

export function LoginsVinculados({
  logins,
  googleDisponivel,
  googleClientId,
}: {
  logins: string[];
  googleDisponivel: boolean;
  googleClientId?: string;
}) {
  const router = useRouter();
  const [erro, setErro] = useState<string | null>(null);
  const [pendente, iniciar] = useTransition();
  const temGoogle = logins.includes("google");

  function desvincular() {
    setErro(null);
    iniciar(async () => {
      const r = await desvincularLogin("google");
      if (r.ok) router.refresh();
      else setErro(r.mensagem);
    });
  }

  return (
    <div className="flex flex-col gap-3">
      <div className="flex flex-wrap items-center justify-between gap-3 rounded-md border border-border px-4 py-3">
        <div className="flex flex-col">
          <span className="text-sm font-medium text-text">Google</span>
          <span className="text-xs text-text-secondary">{temGoogle ? "Vinculado" : "Não vinculado"}</span>
        </div>
        {temGoogle ? (
          <Button type="button" variant="outline" size="sm" onClick={desvincular} disabled={pendente}>
            {pendente ? "Desvinculando…" : "Desvincular"}
          </Button>
        ) : googleDisponivel && googleClientId ? (
          <VincularGoogle clientId={googleClientId} aoErrar={setErro} />
        ) : (
          <span className="text-xs text-text-tertiary">Indisponível no momento</span>
        )}
      </div>
      <p className="text-xs text-text-secondary">O link de acesso enviado por e-mail sempre funciona, com ou sem logins vinculados.</p>
      {erro && (
        <p role="alert" className="text-sm text-danger">
          {erro}
        </p>
      )}
    </div>
  );
}

function VincularGoogle({ clientId, aoErrar }: { clientId: string; aoErrar: (m: string | null) => void }) {
  const router = useRouter();
  const alvo = useRef<HTMLDivElement>(null);
  const [scriptPronto, setScriptPronto] = useState(false);
  const [, iniciar] = useTransition();

  const enviar = useCallback(
    (token: string) =>
      iniciar(async () => {
        aoErrar(null);
        const r = await vincularGoogle(token);
        if (r.ok) router.refresh();
        else aoErrar(r.mensagem);
      }),
    [router, aoErrar],
  );

  useEffect(() => {
    const google = (window as unknown as { google?: GoogleId }).google;
    if (!scriptPronto || !google || !alvo.current) return;
    google.accounts.id.initialize({ client_id: clientId, callback: (r) => enviar(r.credential) });
    google.accounts.id.renderButton(alvo.current, { theme: "outline", size: "medium", text: "signin_with", locale: "pt-BR" });
  }, [scriptPronto, clientId, enviar]);

  return (
    <>
      <Script src="https://accounts.google.com/gsi/client" strategy="afterInteractive" onReady={() => setScriptPronto(true)} />
      <div ref={alvo} aria-label="Vincular conta Google" />
    </>
  );
}
