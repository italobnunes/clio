# Clio · Web

Front em Next.js. Visão geral e decisões em [`../docs/10-stack-e-arquitetura.md`](../docs/10-stack-e-arquitetura.md).

```bash
cp .env.example .env.local   # ajuste CLIO_API_URL se necessário
pnpm install
pnpm dev                     # http://localhost:3000
```

| Script | O que faz |
|---|---|
| `pnpm dev` | Servidor de desenvolvimento |
| `pnpm build` | Build de produção |
| `pnpm lint` / `pnpm typecheck` | ESLint / TypeScript |
| `pnpm api:gen` | Regenera `src/lib/api/schema.d.ts` a partir do OpenAPI da API (com a API rodando) |

> Esta versão do Next.js tem mudanças em relação a versões anteriores: consulte `node_modules/next/dist/docs/` (ver `AGENTS.md`).
