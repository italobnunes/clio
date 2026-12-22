import { ImageResponse } from "next/og";

/**
 * Ícones do app instalável (manifesto e tela inicial do iOS), gerados aqui para não manter
 * PNGs à mão: o pórtico do Museion em ouro sobre o azul da meia-noite (docs/02).
 * "maskable" deixa margem de segurança para os recortes redondos do Android.
 */
const ICONES = {
  "192.png": { tamanho: 192, margem: 0.16 },
  "512.png": { tamanho: 512, margem: 0.16 },
  "maskable-512.png": { tamanho: 512, margem: 0.28 },
  "apple-180.png": { tamanho: 180, margem: 0.18 },
} as const;

type Nome = keyof typeof ICONES;

export function generateStaticParams() {
  return Object.keys(ICONES).map((nome) => ({ nome }));
}

export async function GET(_: Request, { params }: RouteContext<"/icones/[nome]">) {
  const { nome } = await params;
  const icone = ICONES[nome as Nome];
  if (!icone) return new Response(null, { status: 404 });

  const { tamanho, margem } = icone;
  const desenho = Math.round(tamanho * (1 - margem * 2));
  return new ImageResponse(
    (
      <div style={{ width: "100%", height: "100%", display: "flex", alignItems: "center", justifyContent: "center", background: "#0d1330" }}>
        <svg width={desenho} height={desenho} viewBox="0 0 24 24" fill="none" stroke="#c9a227" strokeWidth={1.6} strokeLinecap="round" strokeLinejoin="round">
          <path d="M10 18v-7" />
          <path d="M11.119 2.205a2 2 0 0 1 1.762 0l7.84 3.846A.5.5 0 0 1 20.5 7h-17a.5.5 0 0 1-.22-.949z" />
          <path d="M14 18v-7" />
          <path d="M18 18v-7" />
          <path d="M3 22h18" />
          <path d="M6 18v-7" />
        </svg>
      </div>
    ),
    { width: tamanho, height: tamanho },
  );
}
