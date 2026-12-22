import type { MetadataRoute } from "next";

/** App instalável (docs/10 §5, entrega 1.14). As cores são as do tema escuro, o padrão. */
export default function manifest(): MetadataRoute.Manifest {
  return {
    id: "/",
    name: "Clio",
    short_name: "Clio",
    description: "Seu registro pessoal de livros, filmes e séries.",
    lang: "pt-BR",
    start_url: "/",
    scope: "/",
    display: "standalone",
    orientation: "portrait",
    background_color: "#0d1330",
    theme_color: "#0d1330",
    categories: ["books", "entertainment", "lifestyle"],
    icons: [
      { src: "/icones/192.png", sizes: "192x192", type: "image/png", purpose: "any" },
      { src: "/icones/512.png", sizes: "512x512", type: "image/png", purpose: "any" },
      { src: "/icones/maskable-512.png", sizes: "512x512", type: "image/png", purpose: "maskable" },
    ],
    shortcuts: [
      { name: "Registrar", url: "/registrar", icons: [{ src: "/icones/192.png", sizes: "192x192" }] },
      { name: "Museion", url: "/catalogo", icons: [{ src: "/icones/192.png", sizes: "192x192" }] },
    ],
  };
}
