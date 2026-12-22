import type { NextConfig } from "next";

const nextConfig: NextConfig = {
  /* config options here */
  cacheComponents: true,
  // Imagem Docker (web/Dockerfile): servidor mínimo em .next/standalone. Só no build da imagem,
  // porque no Windows o standalone pode exigir symlinks com privilégio elevado.
  output: process.env.CLIO_STANDALONE === "1" ? "standalone" : undefined,
  // O service worker (public/sw.js) nunca vem do cache HTTP: uma versão nova vale na próxima visita.
  async headers() {
    return [
      {
        source: "/sw.js",
        headers: [
          { key: "Cache-Control", value: "no-cache, no-store, must-revalidate" },
          { key: "Content-Type", value: "application/javascript; charset=utf-8" },
        ],
      },
    ];
  },
  partialPrefetching: true,
  turbopack: {
    rules: {
      "*.css": {
        loaders: ["@tailwindcss/turbopack"],
        as: "*.css",
      },
    },
  },
};

export default nextConfig;
