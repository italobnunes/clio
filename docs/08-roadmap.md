# 08 · Roadmap (reordenado)

Princípios:
- Cada fase entrega um produto **completo e utilizável** antes da próxima começar.
- A identidade visual ([02](02-identidade-visual.md)) vale desde a primeira tela.
- Nada de dados fictícios em produção. Se houver seed de demonstração, ela fica num script separado.

Principais mudanças em relação ao original:
1. **O catálogo externo sobe da fase 4 para a fase 1** (E13).
2. **A exportação de dados sobe da fase 4 para a fase 1** (E15).
3. **Os trilhos de comunidade no Catálogo saem da fase 2 e vão para a 3** (E12).
4. **A importação de outros apps entra na fase 1 ou 2** (L2).
5. **A gamificação fica menor no lançamento** (M1).
6. **Antes do código entra uma fase 0** de fundação.

---

## Fase 0: Fundação (sem código de produto)
- [x] Fechar as decisões de produto bloqueantes de [09](09-decisoes-pendentes.md). Restam D11 e D12, que são ações, não escolhas (itens abaixo).
- [x] Definir a stack → [10-stack-e-arquitetura.md](10-stack-e-arquitetura.md)
- [x] Montar o esqueleto do repositório (`api/`, `web/`, `infra/` com Docker Compose, CI)
- [x] Autenticação de ponta a ponta: e-mail e senha, link mágico, recuperação de senha, Google e sessão com refresh rotativo ([10 §3.3](10-stack-e-arquitetura.md#33-autenticação-e-autorização)). Apple fica para quando houver conta Apple Developer.
- [ ] Confirmar os termos de TMDB, Google Books e Open Library e criar as chaves (D12)
- [ ] Verificar a marca "Clio" (INPI) e o domínio
- [ ] Versionar o logo original em `assets/logo/` e vetorizar a versão monoline
- [ ] Protótipo navegável das telas-chave: Biblioteca, Página da obra, atualizar progresso, ritual de encerramento
- [ ] Rascunho de termos de uso e política de privacidade

## Fase 1: Registro pessoal (MVP)
**Objetivo:** substituir o Skoob/Letterboxd/TV Time de *uma* pessoa, sem comunidade.

| Área | Recorte |
|---|---|
| Identidade | Completa: tokens semânticos, tipografia, ícones customizados, logo, os dois temas |
| Navegação | Biblioteca, Museion/Catálogo (apenas "Continue" e "Lançamentos"), ＋ Registrar, Perfil, busca global. Fórum oculto. |
| Conta | Cadastro com declaração de 16 anos ou mais, login social, recuperação, perfil básico, fuso horário, **exportar dados**, excluir conta, aceite de termos |
| Domínio | Registro + **ciclos**, os 5 status e as transições completas, ritual de encerramento (sem a animação de coroa), "onde consumiu" |
| Acervos | Os três: Rolos de Pergaminho, Anfiteatro, Crônicas, já com a estrutura de acervos extensível ([04 §10](04-dominio-e-regras.md#10-extensibilidade-de-acervos)) |
| Progresso | Completo nos três acervos, incluindo o modo %/minutos de livro e as temporadas de série. Status `em_pausa` e marca "em dia". |
| Anotações | Durante e final, com bloqueador de spoiler (só conteúdo pessoal) |
| Avaliação | Estrelas e selo pessoal "Aclamado" |
| Obras | **Busca em catálogo externo** + cadastro manual + duplicatas por ID externo e por título |
| Telas | Biblioteca, **Página da obra**, Pergaminho do Tempo (versão simples), Configurações, onboarding básico |
| Estatísticas | Mínimo: total no ano por acervo e meta anual por acervo (Clepsidra simples) |
| Offline | Leitura do acervo em cache e fila de atualizações de progresso [D20]; a API aceita `Idempotency-Key` desde já |
| Infra | Exportação de dados e exclusão de conta como jobs; backups diários com restauração testada |

## Fase 2: Dados e descoberta pessoal
| Área | Recorte |
|---|---|
| Importação | CSV de Goodreads, Skoob, Letterboxd, TV Time e Trakt (sem pontuar em ranking) [D9] |
| Catálogo | Trilhos por acervo, gênero, adaptações e clássicos. Página de pessoa. |
| Busca | Filtros avançados (sem usuários e tópicos) |
| Listas | Completas, com os 3 níveis de visibilidade (as públicas ficam acessíveis por link e, no catálogo, a partir da fase 3) |
| Clepsidra | Completa (exceto a retrospectiva) |
| Pergaminho do Tempo | Versão completa |
| Séries | Aviso de "nova temporada disponível" e reabertura automática |
| Notificações | No app (coroa, nova temporada) |

## Fase 3: Comunidade
| Área | Recorte |
|---|---|
| Privacidade | Perfil público opt-in com toggles por seção, prévia, bloqueio |
| Fórum | Completo, com fórum por obra, reações, menções, feed |
| Spoiler | Regras do fórum (declaração obrigatória, título selado, âncora) |
| Moderação | Papéis, painel, denúncias, suspensão, recurso, fila de obras pendentes, regras com aceite, limites de frequência |
| Catálogo | "Em alta", "melhores avaliados", listas públicas em destaque (agregados anônimos [D8]) |
| Página da obra | Nota da comunidade, resenhas públicas, aba Discussões |
| Busca | Usuários e tópicos |
| Notificações | Resposta, menção, reação. Push e e-mail opt-in. |

## Fase 4: Gamificação e refinamento
| Área | Recorte |
|---|---|
| Coroas | Seed inicial com regras computáveis, animação de louro no ritual |
| XP e níveis | Se aprovado [D18] |
| Rankings | Contagem e volume, mensal e anual, opt-in, anti-abuso, recálculo diário |
| Retrospectiva | "Seu ano em Clio", exportável como imagem (ideal lançar em dezembro) |
| App instalável | Refinamento do offline e dos ícones (a base instalável já vem da fase 1) |
| App nativo | Avaliar o início do app Expo sobre a mesma API ([10 §5](10-stack-e-arquitetura.md#5-app-futuro-expo)) |

## Depois (backlog avaliado com dados reais)
**Acervo Frisos (HQ/mangá)**, já especificado em [04 · Apêndice A](04-dominio-e-regras.md#apêndice-a--acervo-futuro-frisos-hqmangá), entra quando houver demanda e uma fonte de metadados viável ·
Rankings por pessoa, gênero e serviço · ligas mensais · desafios sazonais · seguir usuários [D17] · clubes de leitura estruturados · integração "onde assistir" · recursos premium [D1].
