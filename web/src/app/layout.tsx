import type { Metadata, Viewport } from "next";
import { Cinzel, Cormorant_Garamond, Inter } from "next/font/google";
import { COOKIE_TEMA, TEMA_PADRAO } from "@/lib/tema";
import "./globals.css";

// Fontes servidas pelo próprio app (sem requisições ao Google em tempo de execução).
const cinzel = Cinzel({
  variable: "--font-cinzel",
  subsets: ["latin"],
  weight: ["500", "600"],
});

const cormorant = Cormorant_Garamond({
  variable: "--font-cormorant",
  subsets: ["latin"],
  weight: ["400", "500", "600"],
  style: ["normal", "italic"],
});

const inter = Inter({
  variable: "--font-inter",
  subsets: ["latin"],
});

export const metadata: Metadata = {
  title: {
    default: "Clio",
    template: "%s · Clio",
  },
  description: "Seu registro pessoal de livros, filmes e séries.",
  applicationName: "Clio",
  appleWebApp: { capable: true, title: "Clio", statusBarStyle: "black-translucent" },
  icons: { apple: "/icones/apple-180.png" },
};

export const viewport: Viewport = {
  themeColor: "#0d1330",
};

/**
 * Aplica o tema salvo antes da primeira pintura, sem ler cookies no servidor
 * (o que tiraria o app inteiro do prerender). Ver o guia "Preventing Flash" do Next.
 */
const scriptDoTema = `(function(){try{var m=document.cookie.match(/(?:^|; )${COOKIE_TEMA}=(escuro|claro|sistema)(?:;|$)/);if(m)document.documentElement.setAttribute("data-tema",m[1])}catch(e){}})()`;

export default function RootLayout({ children }: LayoutProps<"/">) {
  return (
    <html
      lang="pt-BR"
      data-tema={TEMA_PADRAO}
      suppressHydrationWarning
      className={`${cinzel.variable} ${cormorant.variable} ${inter.variable} h-full antialiased`}
    >
      <head>
        <script dangerouslySetInnerHTML={{ __html: scriptDoTema }} />
      </head>
      <body className="flex min-h-full flex-col">{children}</body>
    </html>
  );
}
