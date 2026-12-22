# 09 · Decisões

🔴 = bloqueia a fase 1 · 🟡 = bloqueia uma fase posterior · ⚪ = pode esperar

Ao decidir, registre aqui (data e escolha) e atualize o documento afetado.

## ✅ Decididas

| # | Decisão | Escolha | Data | Documentos atualizados |
|---|---|---|---|---|
| D2 | Escopo de mídia | **3 acervos no lançamento:** livro, filme e série, com **estrutura extensível** de acervos. Anime → série, audiolivro/e-book → livro. **HQ/mangá fica fora** da fase inicial, especificado como acervo futuro. *(Revisado no mesmo dia: a primeira escolha foi 4 acervos.)* | 2026-12-20 | 01, 02, 03, 04 (§10 e Apêndice A), 05, 06, 07, 08 |
| D2b | Nome reservado para o acervo futuro de HQ | **Frisos**: os frisos narrativos (Partenon, Coluna de Trajano) eram as histórias em imagens sequenciais da antiguidade | 2026-12-20 | 02, 04 (Apêndice A) |
| D3 | Aba "Buscar" | **Busca global** (ícone no header + `/` e Ctrl/Cmd+K) e **aba central "＋ Registrar"** | 2026-12-20 | 03 |
| D4 | Pausa e séries em andamento | **Novo status `em_pausa`**. Séries em andamento ficam `concluido` com a **marca "em dia"** e reabrem quando sai novidade | 2026-12-20 | 03, 04, 07, 08 |
| D5 | Nomes temáticos | Filmes = **Anfiteatro**. O Catálogo ganha o título **Museion** (rótulo curto da aba continua "Catálogo") | 2026-12-20 | 02, 03, 04, 05, 08 |
| D7 | Favorito e reações | Favoritar = **lucerna** (lamparina). Reação "aclamar" → **"apreciar"**. A coroa fica exclusiva para conquistas e logo. | 2026-12-20 | 02, 04, 05 |
| D10 | Idade mínima | **16+**, declarada no cadastro | 2026-12-20 | 01, 03, 07, 08 |
| D21 | Plataforma e stack | **Web instalável primeiro, app nativo (Expo) no futuro.** Backend: **Web API ASP.NET Core** + PostgreSQL + ASP.NET Identity + Cloudflare R2. Front: **Next.js**. **Supabase descartado**: com a API como única porta de acesso, sobrariam só Postgres, Auth e Storage, com substitutos abertos e sem lock-in de custo. | 2026-12-20 | 10 |
| D15 | Meta anual | **Por acervo**, em obras (ciclos) concluídas, cada uma opcional. Um recipiente da Clepsidra por acervo com meta. | 2026-12-20 | 03, 04, 06, 07, 08 |
| D20 | Offline na fase 1 | **Mínimo na fase 1:** o app é instalável, as páginas já abertas (biblioteca, obras, Museion) ficam no aparelho para leitura e só a atualização de progresso entra numa fila offline (IndexedDB, com `Idempotency-Key`). Uma atualização que chega depois de o registro mudar em outro lugar é recusada (409 `registro_desatualizado`). Offline completo fica para a fase 4. | 2026-12-21 | 08, 10 |

## 🔴 Ainda bloqueando a fase 1 (não são escolhas de produto)

| # | Decisão | Próximo passo | Prio |
|---|---|---|---|
| D11 | Marca "Clio" | **Ação:** busca no INPI (classes 9, 41 e 42) e checagem de domínio. Conflitos conhecidos: Clio (software jurídico), Renault Clio, Clio Awards. Ter variações de reserva ("Clio Musa", "Clio.app"). | 🔴 |
| D12 | Fontes de catálogo externo | **Fontes escolhidas:** TMDB (filmes e séries) e Open Library (livros), atrás de adaptadores com fallback manual; Google Books fica para depois. **Termos conferidos** em dez/2026 ([10 §3.5](10-stack-e-arquitetura.md#35-catálogos-externos-d12)): o TMDB é gratuito só para uso não comercial, pede logo e aviso nos créditos e limita a 6 meses o tempo dos dados guardados; a Open Library limita a 3 req/s com contato no User-Agent. Isso pesa na D1: um plano pago exige contrato com o TMDB. **Falta:** a chave do TMDB (user-secrets em dev, segredo em produção) e o contato do User-Agent da Open Library. | 🟡 |

## 🟡 / ⚪ Pendentes

| # | Decisão | Opções | Recomendação | Prio |
|---|---|---|---|---|
| D1 | Público-alvo, métricas e modelo de negócio | gratuito · freemium · doação | Freemium leve, decidido antes da fase 3 (afeta o que reservar) | 🟡 |
| D6 | Nota por ciclo | só no registro · também por ciclo | Só no registro no lançamento | ⚪ |
| D8 | Agregados da comunidade a partir de registros privados | permitir anonimizado · só de perfis públicos | Anonimizado, com mínimo de 5, declarado na política | 🟡 |
| D9 | Importação: quais apps e em que fase | | Goodreads, Letterboxd e TV Time primeiro; Skoob depende de o formato de exportação existir | 🟡 |
| D13 | Limites de texto, histórico de edição, troca de username | | Resenha 5.000 · anotação 1.000 · bio 160 · username a cada 30 dias · edição visível só como "editado" | 🟡 |
| D14 | Validação de obras criadas por usuário | moderador · automático (N usuários) · ambos | Ambos: automático com 3 usuários independentes, ou moderador | 🟡 |
| D16 | Posts após excluir a conta | anonimizar · apagar | Anonimizar ("[usuário removido]") e apagar se o usuário pedir | 🟡 |
| D17 | Seguir usuários | não · sim | Não no lançamento | 🟡 |
| D18 | XP e níveis | manter · só Coroas | Só Coroas no lançamento; XP avaliado depois | 🟡 |
| D19 | Visitantes não logados | veem o conteúdo público · tudo exige login | Páginas de obra, lista pública e perfil público abertas (ajuda o SEO e o compartilhamento) | 🟡 |
| T1–T7 | Decisões técnicas menores (tokens, jobs, hospedagem de produção, e-mail, busca, imagem) | | Ver [10 §9](10-stack-e-arquitetura.md#9-decisões-técnicas-em-aberto) | 🟡 |
| D22 | Idiomas | só pt-BR · pt-BR com estrutura pronta para outros | pt-BR, com os textos centralizados desde o início | ⚪ |
| D23 ★ | Quando incluir o acervo Frisos (HQ/mangá) | gatilho por demanda · data fixa | Avaliar após a fase 3, com dados de pedidos dos usuários e a fonte de metadados validada | ⚪ |
