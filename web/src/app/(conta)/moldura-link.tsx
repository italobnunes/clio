import Link from "next/link";

/** Link de e-mail aberto sem os parâmetros esperados. */
export function LinkIncompleto() {
  return (
    <div className="flex flex-col gap-4">
      <p role="alert" className="text-sm text-danger">
        Este link está incompleto. Copie o endereço inteiro do e-mail ou peça um novo.
      </p>
      <Link href="/entrar" className="text-center text-sm text-accent-text underline-offset-4 hover:underline">
        Voltar para a entrada
      </Link>
    </div>
  );
}

export function parametrosDoLink(params: Record<string, string | string[] | undefined>) {
  const { u, t } = params;
  return typeof u === "string" && typeof t === "string" && u && t ? { u, t } : null;
}
