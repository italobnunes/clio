# 10 · Stack e arquitetura

> Decidido em 2026-12-20. Substitui a §12 do prompt original (React + Vite + Supabase).
> Versões: usar as estáveis atuais no início do projeto. No .NET, a LTS vigente (.NET 10).

## 1. Resumo das decisões

| Camada | Escolha | Por quê |
|---|---|---|
| Plataforma | **Web instalável primeiro** (mobile-first); **app nativo numa fase futura** consumindo a mesma API | Um código só no lançamento, páginas públicas indexáveis (D19) e app sem retrabalho depois |
| Backend | **Web API ASP.NET Core (C#)**, monolito modular | Regras de domínio centralizadas e testáveis; domínio do desenvolvedor; um contrato para web e app |
| Banco | **PostgreSQL** padrão, em qualquer provedor | Modelo muito relacional; portabilidade total (`pg_dump`) |
| Acesso a dados | **EF Core + Npgsql**; migrações controladas pela API | |
| Autenticação | **ASP.NET Core Identity** com usuários no próprio banco; Google e Apple via login externo; magic link | Sem dependência de serviço pago; dados de usuário sob nosso controle (LGPD) |
| Arquivos | **Cloudflare R2** (compatível com S3) | Sem custo de tráfego de saída; capas e avatares |
| E-mail | Provedor transacional atrás de uma interface (Resend, Amazon SES ou Brevo) [T5] | Verificação, magic link, notificações |
| Jobs | **Hangfire** com armazenamento em Postgres [T2] | Rankings diários, detecção de temporadas, limpeza |
| Tempo real | **SignalR** (fase 3) | Notificações do fórum |
| Front web | **Next.js + TypeScript + Tailwind + shadcn/ui** | SSR para páginas públicas, ecossistema mobile/offline maduro, base React para o app futuro |
| App futuro | **Expo (React Native)** | Reaproveita o cliente tipado e os padrões do front |
| **Fora** | ~~Supabase~~ | Com a API como única porta, sobrariam só Postgres, Auth e Storage, e todos têm substitutos abertos (ver histórico em [09](09-decisoes-pendentes.md)) |

## 2. Visão geral

```
                    ┌──────────────────────────┐
Navegador / PWA ───►│ Next.js (web)            │
                    │  · SSR de páginas públicas│
                    │  · sessão em cookie       │──┐
                    └──────────────────────────┘  │  HTTPS + Bearer
App Expo (futuro) ────────────────────────────────┤
                                                  ▼
                    ┌───────────────────────────────────────────┐
                    │ API ASP.NET Core  (/v1, OpenAPI)          │
                    │  Módulos: Contas · Catálogo · Biblioteca  │
                    │  Anotações · Listas · Comunidade ·        │
                    │  Moderação · Gamificação · Notificações   │
                    │  Hangfire (jobs) · SignalR (fase 3)       │
                    └──┬───────────┬───────────┬──────────┬─────┘
                       ▼           ▼           ▼          ▼
                  PostgreSQL   Cloudflare R2  E-mail   Catálogos externos
                  (dados +     (imagens)      transac.  TMDB · Google Books ·
                   Identity +                           Open Library
                   Hangfire)
```

**Regra de ouro:** nenhum cliente acessa o banco, o storage ou os catálogos externos diretamente. Toda leitura e toda escrita passam pela API. A única exceção é o upload de imagem: a API gera uma URL assinada de curta duração e o cliente envia o arquivo direto para o R2.

## 3. Backend (ASP.NET Core)

### 3.1 Estrutura da solução
Um **monolito modular**: um único deploy, com módulos separados por pasta e namespace. Microserviços não se justificam nesta escala.

```
api/
  Clio.sln
  src/
    Clio.Domain/          entidades, enums, regras puras (estados/ciclos, spoiler, coroas)
    Clio.Application/     casos de uso por módulo (comandos/consultas), validação, DTOs
    Clio.Infrastructure/  EF Core, Identity, R2, e-mail, catálogos externos, Hangfire
    Clio.Api/             endpoints, autenticação, OpenAPI, rate limiting, ProblemDetails
  tests/
    Clio.Domain.Tests/        unitários (máquina de estados, spoiler, regras de coroa)
    Clio.Api.IntegrationTests/  Postgres real via Testcontainers
```

- Casos de uso como **handlers simples**, sem MediatR. Mapeamento **manual** ou gerado em compilação, sem AutoMapper. As duas bibliotecas passaram a ter licença comercial, e nenhuma é necessária aqui.
- As regras de negócio dos docs [04](04-dominio-e-regras.md) e [06](06-gamificacao.md) moram em `Clio.Domain` e têm cobertura de teste obrigatória: transições de status, ciclos, "em dia", proteção contextual de spoiler e anti-abuso.

### 3.2 Convenções da API
- REST com versionamento no caminho (`/v1/...`); **OpenAPI** gerado pela própria API. Esse contrato é a fonte dos clientes web e app.
- Erros no padrão **ProblemDetails** (RFC 9457), com mensagens em pt-BR para o usuário. Erros de validação vêm por campo (`errors`); erros de regra trazem a extensão `codigo` (ex.: `obra_duplicada`, `obras_semelhantes`).
- **Enums** viajam como texto em snake_case (`em_andamento`, `livro`), os mesmos códigos dos docs.
- **Paginação por cursor** em listas longas (fórum, catálogo, biblioteca, Pergaminho do Tempo).
- **Idempotência:** endpoints de escrita que podem vir da fila offline (progresso, mudança de status, anotação) aceitam o cabeçalho `Idempotency-Key`. A mesma chave nunca gera uma escrita duplicada.
  - **Como está implementado (1.4):** filtro de endpoint (`.ComIdempotencia()`) nas escritas de registro e no cadastro de obra. A chave vale por pessoa e por 7 dias (tabela `chaves_idempotencia`; eram 24 horas até a 1.14, quando a fila offline passou a poder reenviar dias depois). Um job diário do Hangfire (`limpar-chaves-idempotencia`) apaga as vencidas. A primeira requisição reserva a chave; a resposta (status, corpo, `Location`) é guardada e devolvida igual nas repetições, com o cabeçalho `Idempotent-Replayed: true`. Repetir a chave em outra requisição (método, caminho ou corpo diferentes) dá 422 `idempotency_key_reutilizada`; enquanto a primeira não termina, 409 `requisicao_em_andamento`. Erros 5xx liberam a chave para nova tentativa. No web, cada intenção do usuário gera uma chave, mantida nas novas tentativas até a API responder de forma definitiva.
- **Rate limiting** com o middleware nativo, por usuário e por IP. Limites mais baixos para contas novas no fórum ([05](05-comunidade-e-moderacao.md)).
- **Output caching** para respostas públicas (página de obra, lista pública, perfil público).
- CORS restrito às origens do front.

### 3.3 Autenticação e autorização
- **ASP.NET Core Identity** guarda usuários, senhas (hash), logins externos e tokens no Postgres.
- **Login social:** o cliente obtém o *ID token* do Google ou da Apple. A API valida esse token (assinatura, emissor e audiência), vincula ou cria a conta e emite os tokens do Clio. Esse fluxo serve igual para a web e para o app.
- **Magic link:** token de uso único gerado pelo Identity, enviado por e-mail, com validade curta.
- **Tokens do Clio:** *access token* JWT de vida curta (~15 min) mais *refresh token* rotativo, guardado com hash e revogável (logout, troca de senha, suspensão) [T1].
- **Na web,** os tokens ficam em **cookies httpOnly** geridos pelo servidor do Next.js, nunca em `localStorage`.
- **Autorização** na API, por política: dono do recurso, papel (`usuario | moderador | admin`), visibilidade (privado, link, público) e bloqueios. Os requisitos de acesso de [07](07-modelo-de-dados.md#requisitos-de-acesso-sem-tecnologia) viram testes de integração.
- **Apple:** exige conta Apple Developer (anual), necessária também para o app futuro.

#### Como está implementado (Fase 0)
- **Endpoints** em `/v1/auth`: `cadastro`, `confirmar-email`, `confirmar-email/reenviar`, `entrar`, `link`, `link/entrar`, `senha/esqueci`, `senha/redefinir`, `google`, `provedores`, `renovar` e `sair`, mais `GET /v1/eu`. Erros em ProblemDetails, com a extensão `codigo` (`credenciais_invalidas`, `email_nao_confirmado`, `conta_bloqueada`, `link_invalido`, `termos_necessarios`, `sessao_expirada`, `login_externo_indisponivel`).
- **Senha:** mínimo de 10 caracteres, sem regras de composição (NIST 800-63B). Bloqueio de 15 min após 5 erros. E-mail confirmado é obrigatório para entrar.
- **Sem enumeração de contas:** cadastro, link, reenvio e "esqueci a senha" sempre respondem 202. Se o e-mail já tem conta, o dono recebe um aviso por e-mail.
- **Links por e-mail** (confirmação 3 h, acesso 15 min, redefinição 3 h) são de uso único: o *security stamp* é trocado ao usar. No web, a página do link só gasta o token **no clique do botão**, porque leitores de e-mail e antivírus abrem links sozinhos.
- **Sessões** (`sessoes_refresh`): o refresh token (30 dias) é guardado como SHA-256 e organizado em famílias. Cada renovação gira o token. Reapresentar um token já usado, fora de uma tolerância de 30 s (abas concorrentes), revoga a família inteira. Redefinir a senha revoga todas as sessões.
- **Google:** o ID token é validado com `Google.Apis.Auth`. Uma conta nova exige a declaração de 16+ e o aceite dos termos (`422 termos_necessarios`). Um e-mail já cadastrado é vinculado se o Google o der como verificado. O login fica habilitado só com `Autenticacao:GoogleClientIds` (API) e `NEXT_PUBLIC_GOOGLE_CLIENT_ID` (web).
- **Limite de tentativas** por IP nos fluxos de conta (`LimiteTentativas:AutenticacaoPorMinuto`, padrão 20). O web repassa `X-Forwarded-For`. Em produção, configurar `KnownProxies/KnownNetworks`.
- **Web:** cookies `clio_at` e `clio_rt` (httpOnly, `SameSite=Lax`, `Secure` em produção). O `src/proxy.ts` renova a sessão quando o cookie de acesso expira. As Server Actions em `app/(conta)/acoes.ts` falam com a API.
- **Configuração:** a chave JWT (`Autenticacao:Jwt:Chave`, ≥ 32 caracteres) e `Autenticacao:UrlWeb` são obrigatórias, e a API não sobe sem elas. A chave de desenvolvimento (commitada em `appsettings.Development.json`) só é aceita nos ambientes `Development` e `Testing`; em qualquer outro, a API se recusa a subir (`ValidacaoChaveJwt`). Em dev, os e-mails caem no Mailpit (http://localhost:8025). **Pendente para produção:** persistir as chaves do Data Protection (senão os links pendentes morrem a cada deploy) e guardar a chave JWT num cofre de segredos.

### 3.4 Dados
- **EF Core + Npgsql.** Migrações versionadas no repositório e aplicadas no deploy.
- Tabelas e colunas em `snake_case` (convenção de nomes do EF), nomes de domínio em português, como nos docs.
- Extensões do Postgres: `unaccent` e `pg_trgm` (busca em pt-BR tolerante a acentos e a erros de digitação) e `citext` (username sem diferenciar maiúsculas).
- `jsonb` só onde o dado é realmente flexível (regra de coroa, flags de visibilidade, preferências).
- **Datas:** tudo em UTC (`timestamptz`). Os cálculos que dependem do dia do usuário (sequência da Coroa da Constância, limite diário, meta anual) usam o **fuso do perfil**, com **NodaTime**. *Na prática (1.11):* datas de início e término de ciclo são guardadas como datas do calendário da pessoa (`date`), então só o "hoje" precisa de fuso. A classe `Calendario` resolve isso com `TimeZoneInfo` e IDs IANA, e o NodaTime fica para quando houver cálculo com horário (ex.: sequência diária da Coroa da Constância).
- Exclusão lógica (`deletado_em`) no conteúdo do fórum. A exclusão de conta é física para os dados pessoais e anonimiza o resto ([04 §8](04-dominio-e-regras.md#8-privacidade)).
- **Busca:** Postgres no lançamento. Um motor dedicado (ex.: Meilisearch) só se a busca virar gargalo [T6].
  - **Como está implementado (1.3):** o termo passa pela mesma normalização dos títulos gravados (`Texto.Normalizar`: sem acento, caixa e pontuação), que faz o papel do `unaccent` com a mesma função na gravação e na busca. Índices GIN `gin_trgm_ops` em `titulo_normalizado`, `titulo_original_normalizado` e `pessoas.nome_normalizado` atendem trecho (`LIKE`) e erro de digitação (`<%`, word similarity, a partir de 3 letras).
  - Casa por título, título original ou nome de quem assina. Relevância: título exato > começa com o termo > semelhança. Só entram obras visíveis para quem busca.
  - Full-text (`tsvector`) ficou de fora: stemming não ajuda em títulos e nomes. Volta a ser considerado se a busca passar a cobrir textos longos (sinopse, fórum).
  - `GET /v1/busca?q=&tipo=`; termos com menos de 2 letras não trazem resultados. No web, o diálogo chama o Route Handler `/api/busca` (o navegador não fala com a API), que devolve também a lista de acervos para filtros e grupos. As buscas recentes ficam no `localStorage` do navegador.

### 3.5 Catálogos externos (D12)
- Uma interface `ICatalogoExterno` por tipo, com um adaptador por fonte:
  - **Filmes e séries:** TMDB (incluindo temporadas, episódios e duração).
  - **Livros:** Google Books e Open Library (com ISBN).
- Quando o usuário escolhe um resultado, a obra é **gravada no nosso banco** com `ids_externos`. Depois disso o app nunca depende da fonte para exibi-la.
- Clientes HTTP com resiliência (retry, timeout, circuit breaker) e cache curto das buscas.
- **Fallback obrigatório:** se a fonte falhar ou não houver chave configurada, a busca devolve só resultados locais mais a opção "cadastrar manualmente".
- **Já no lugar (1.3):** a interface `ICatalogoExterno` (fonte, acervos cobertos, `BuscarAsync`). A busca consulta as fontes dos acervos pedidos em paralelo, com prazo de 4 s, e responde `externo.situacao` = `nao_configurada | ok | indisponivel`. Resultados externos que já estão no catálogo (mesma fonte e ID) são omitidos. Nenhum adaptador registrado ainda: eles chegam na 1.10.
- *Implementado na 1.13:* `LancamentosAsync(tipo)` na interface (padrão: nenhum). O TMDB usa o `discover`: filmes com estreia no Brasil (cinema ou streaming) nos últimos 60 dias e primeira estreia no mundo nos últimos 8 meses, para deixar relançamentos de fora; séries pela primeira exibição nos últimos 60 dias; só com pôster, 20 por acervo, das mais populares, em cache por 6 horas (`Catalogos:DiasLancamentos`, `Catalogos:MinutosCacheLancamentos`). A Open Library não tem um feed confiável de lançamentos, então os livros ficam fora do trilho por enquanto.
- Job semanal para atualizar metadados de séries "em andamento" (novas temporadas → aviso "em dia").
- **Termos conferidos (dez/2026):**
  - **TMDB:** uso gratuito só **não comercial**; cobrar dos usuários exige contrato por escrito com o TMDB (sales@themoviedb.org). Atribuição: o logo do TMDB, menos destacado que o do Clio, e o aviso "This product uses TMDB and the TMDB APIs but is not endorsed, certified, or otherwise approved by TMDB." numa seção de créditos. Dados guardados podem ter **no máximo 6 meses**: é preciso atualizar ou descartar. Cerca de 40 req/s; respeitar 429. Proibido usar os dados para treinar modelos.
  - **Open Library:** 1 req/s anônimo, 3 req/s com User-Agent que traga nome do app e contato. Sem uso em massa, e não é feita para ser o backend de um serviço comercial de alto tráfego. Capas por ID sem limite (por ISBN, 100 a cada 5 min); apontar direto para `covers.openlibrary.org` é o uso previsto, com um link de volta como cortesia.
  - **Google Books:** ficou para depois; conferir os termos quando entrar.
- **Implementado na 1.10:**
  - Adaptadores `CatalogoTmdb` (filmes e séries; IDs `filme/N` e `serie/N`) e `CatalogoOpenLibrary` (livros; ID da obra, como `OL27448W`; termo com cara de ISBN vira `isbn:`). Cada um tem seu `HttpClient` tipado com `AddStandardResilienceHandler`: 3 s por tentativa, 8 s no total, 1 nova tentativa e circuit breaker com janela de 30 s. Buscas ficam 10 min em `IMemoryCache`. Texto externo passa por uma limpeza que tira caracteres de controle (os catálogos de biblioteca marcam artigos com U+0098/U+009C).
  - Configuração em `Catalogos` (appsettings). O token de leitura do TMDB vai em user-secrets (`Catalogos:Tmdb:TokenLeitura`); sem ele, o TMDB não é registrado e a busca responde `nao_configurada` para filmes e séries. A Open Library liga por `Catalogos:OpenLibrary:Ativo` e usa `Catalogos:OpenLibrary:Contato` no User-Agent, quando preenchido.
  - `POST /v1/obras/importar` (fonte, idExterno) grava a obra: 201 se criou, 200 se já existia (sem consultar a fonte de novo), 404 se a fonte não acha, 422 `dados_incompletos` (ex.: série sem temporadas; o caminho é cadastrar à mão) e 503 `catalogo_indisponivel`. A obra importada já nasce **validada**, com o ID externo, a capa de origem e `sincronizada_em`. Gêneros que o Clio não tem são ignorados.
  - Na web, a busca global lista os resultados externos dentro de cada acervo, com capa e a fonte. Escolher um importa e abre a página da obra. A página mostra a fonte dos dados com link, e Configurações tem a seção "Sobre e créditos" com o aviso do TMDB e o link da Open Library.
  - O logo oficial do TMDB (versão curta, sem alterações) fica em `web/public/creditos/tmdb.svg`, na seção de créditos.
  - *Implementado na 1.15:* o job diário `sincronizar-obras-tmdb` (Hangfire, 3h) atualiza as obras importadas do TMDB com mais de 150 dias (`Catalogos:DiasMaximosSemSincronizar`, um mês de folga antes dos 6 meses dos termos) e, toda semana, as séries em andamento (`Catalogos:DiasSincronizacaoSeriesEmAndamento`), até 300 por execução, das mais antigas primeiro. O que a fonte deixou de informar fica como estava; créditos e gêneros seguem a fonte; temporadas nunca somem e o total de episódios só cresce, para não desfazer o progresso de ninguém. Obra que sumiu do TMDB ou veio incompleta fica como está e aparece no log para revisão; se a fonte não responde, tenta no dia seguinte. O aviso "nova temporada" fica para a fase 2.
- **Uso comercial:** se o Clio passar a cobrar, o TMDB exige contrato, e a Open Library deixa de servir como fonte principal. Rever antes de qualquer plano pago.

### 3.6 Imagens (R2)
- Upload de capa e avatar por **URL assinada** gerada pela API. Depois do upload, a API valida tipo e tamanho e gera variantes redimensionadas.
- Biblioteca de imagem com licença permissiva (ex.: SkiaSharp, MIT). A licença do ImageSharp é restrita conforme a receita da empresa [T7].
- Capas de catálogos externos ficam como URL de origem (com cache via Next.js) e só são copiadas se os termos permitirem.

*Implementado na 1.9:*
- **Fluxo:**
  1. `POST /v1/imagens/envios` com tipo e tamanho: a API devolve uma URL assinada de PUT (10 minutos) para `envios/{usuário}/{envio}`.
  2. O navegador manda o arquivo direto para o armazenamento.
  3. `PUT /v1/obras/{id}/capa` ou `PUT /v1/eu/avatar` com o `envioId`. A API lê o arquivo, confere o conteúdo de novo e grava as variantes numa versão nova. Depois apaga o envio e a versão anterior. `DELETE` nas mesmas rotas tira a imagem.
- **Regras:** JPEG, PNG ou WebP, até 5 MB, com lados entre 64 e 6000 px. O original não é guardado.
- **Variantes:** WebP, recortadas no centro, sem metadados e com a orientação EXIF aplicada. Capa 2:3 em 160, 320 e 640 px de largura; avatar quadrado em 64, 128 e 256 px. Ficam em `capas/{obra}/{versão}/{largura}.webp` (ou `avatares/…`), com cache imutável: trocar a imagem muda a URL.
- **Respostas:** obra (detalhe, busca e biblioteca) e `/v1/eu` trazem `capa`/`avatar` com `url` (a variante do meio) e `variantes`, para o `srcset`.
- **Quem troca a capa:** quem cadastrou, enquanto a obra está pendente (`podeEditarCapa`). Em obra validada, 403 `capa_bloqueada`: a troca passa pela moderação (fase 3).
- **Capas externas:** a URL de origem entra com os adaptadores, na 1.10.
- **Produção (R2):** configurar uma regra de ciclo de vida que apague `envios/` com mais de 1 dia, para envios que nunca foram confirmados. O bucket precisa de domínio público (`Armazenamento:UrlPublica`) e de CORS liberando PUT a partir do domínio da web.

### 3.7 Jobs (Hangfire)
| Job | Frequência | Fase |
|---|---|---|
| Atualizar séries em andamento (novas temporadas) | semanal | 2 |
| Avaliar coroas pendentes | após evento + diário | 4 |
| Calcular `ranking_snapshot` | diário | 4 |
| Exportação de dados do usuário (gera o ZIP e envia link) ✅ | sob demanda | 1 |
| Limpar exportações expiradas ✅ | diário (04:00 UTC) | 1 |
| Exclusão definitiva de conta ✅ (imediata, sem carência por enquanto) | sob demanda, logo após o pedido | 1 |
| Resumo semanal por e-mail | semanal | 3 |

Armazenamento no próprio Postgres (esquema `hangfire`, criado na primeira subida), 2 workers, sem painel exposto. Os serviços enfileiram por `IFilaJobs` (Infrastructure/Jobs); com `Jobs:Ativo=false` o Hangfire não é registrado, e os testes de integração usam uma fila falsa que roda os jobs quando o teste manda. Um job que falha é repetido pelo Hangfire, por isso a exclusão tolera passos já feitos.

### 3.8 Observabilidade
Logs estruturados sem dados pessoais (sem e-mail e sem texto de anotação), **OpenTelemetry** para traces e métricas, e rastreamento de erros (ex.: Sentry, que tem plano gratuito). Health checks para o host.

## 4. Front web (Next.js)

| Tema | Escolha |
|---|---|
| Framework | Next.js (App Router) + TypeScript estrito |
| Estilo | Tailwind CSS com os **tokens semânticos** de [02](02-identidade-visual.md) como variáveis CSS, cada um com `light-dark(claro, escuro)`; shadcn/ui (Radix: acessibilidade de base), com os componentes **adaptados aos tokens do Clio** (no shadcn, `accent` é o hover discreto; aqui é o dourado) |
| Tema | Escuro (padrão), claro ou sistema. Guardado em `preferencias` na API (segue a conta) e espelhado no cookie `clio_tema`, que um script inline no `<head>` lê antes da pintura: sem flash e sem ler cookies no layout raiz, que continua prerenderizado |
| Sessão e rotas | Cookies httpOnly `clio_at`/`clio_rt`. O `proxy.ts` renova o token e faz o redirecionamento otimista (sem sessão → `/entrar?destino=`); o DAL (`lib/sessao.ts`) confirma no servidor. Leitura da sessão sempre atrás de `<Suspense>` (Cache Components) |
| Fontes | Cinzel, Cormorant Garamond e Inter **servidas pelo próprio app** (otimização de fontes do Next), sem chamar o Google em tempo de execução |
| Cliente da API | Gerado a partir do OpenAPI (ex.: `openapi-typescript` + `openapi-fetch`). Tipos sempre em sincronia com o backend. |
| Dados no cliente | TanStack Query (cache, revalidação, atualizações otimistas do progresso) |
| Formulários | Server Actions + `useActionState` (padrão do Next, funcionam sem JS); a validação de verdade é da API, que devolve erros por campo. react-hook-form + zod só se um formulário precisar de validação rica no cliente. Formulários com listas dinâmicas (cadastro de obra) guardam o estado no cliente, mandam o corpo em JSON num campo oculto e enviam por `onSubmit` + `startTransition`, porque a action de `<form>` reinicia o formulário e desmarcaria checkboxes controlados |
| Gráficos | Recharts (Clepsidra, gráfico de ritmo, heatmap) |
| Reordenar listas | dnd-kit |
| Markdown | Renderização restrita (negrito, itálico, citação) e sanitizada |
| Textos e datas | Textos centralizados (ex.: next-intl), só pt-BR no lançamento (D22); `Intl` para datas e números |
| App instalável / offline | Service worker escrito à mão (`public/sw.js`, sem dependência): cache do acervo e **fila offline** em IndexedDB, cada item com `Idempotency-Key` |
| Páginas públicas | SSR com cache e revalidação; metadados e imagem de prévia para compartilhamento |
| Retrospectiva "Seu ano em Clio" | Imagem gerada no servidor (geração de imagem do Next) |
| Testes | Vitest (componentes e utilitários) + Playwright (fluxos: registrar, progresso, ritual de encerramento, spoiler) |

## 5. App futuro (Expo)
Quando chegar a vez: Expo + React Native com o mesmo cliente gerado do OpenAPI, login social nativo (o mesmo fluxo de *ID token* da §3.3), push via Expo Notifications (a API ganha o registro de dispositivo), widget "continuar de onde parou". **A API já nasce pronta para isso:** autenticação por *bearer token*, versionamento e idempotência.

## 6. Repositório

```
clio/
  api/            solução .NET (§3.1)
  web/            Next.js
  docs/           esta documentação
  assets/logo/    logo original + vetores
  infra/
    docker-compose.yml   Postgres (porta 5434) · Mailpit (e-mail local) · SeaweedFS (S3, porta 8334)
    seaweedfs/s3.dev.json  chaves S3 só de desenvolvimento
  .github/workflows/     CI
```

**Storage local (S3):** ✅ SeaweedFS (`weed mini`) no compose, desde a 1.9, na porta 8334, com o bucket `clio` de leitura anônima (como o domínio público do R2). As chaves de desenvolvimento ficam em `infra/seaweedfs/s3.dev.json`. Foi escolhido no lugar do Garage por já estar em uso em outro projeto local e por aceitar CORS sem configuração extra. O MinIO saiu da disputa ao encerrar a distribuição da edição comunitária.

**CI** (GitHub Actions) a cada push na `main` e a cada PR: build e testes da API (com Testcontainers), verificação de migrações pendentes, lint, typecheck e build do web. *A seguir:* verificar que o cliente gerado do OpenAPI está em dia.

**Esqueleto implementado (2026-12-20):** solução .NET com os 4 projetos e 2 projetos de teste; Identity com tabelas em português (`usuarios`, `papeis`, …) e as extensões `unaccent`, `pg_trgm` e `citext` na migração `Inicial`; endpoints `/health` e `/v1/status`; front com tokens semânticos (claro/escuro), as três fontes e cliente tipado consumindo a API.

## 7. Ambientes e hospedagem

| Ambiente | API | Postgres | Web | Imagens | E-mail |
|---|---|---|---|---|---|
| **Dev** | local (`dotnet run`) | Docker | local (`next dev`) | MinIO (Docker) | Mailpit (Docker) |
| **Beta fechado** | container (Railway ou Fly.io) | Neon (gratuito) | Vercel ou o mesmo host da API | R2 (gratuito) | provedor (gratuito) |
| **Produção** [T3] | VPS com Docker **ou** Azure App Service | mesmo VPS (com backups no R2) **ou** Neon/Azure PostgreSQL | idem | R2 | provedor |

- O plano gratuito da Vercel não permite uso comercial. Para a produção comercial, usar o plano pago ou hospedar o Next.js junto com a API.
- **Backups:** diários, com retenção de 30 dias e **teste de restauração** antes do lançamento.
- Preços e termos mudam: revisar na hora de contratar.

**Implementado na 1.15 (independente do host, que segue em aberto em T3 e T4):**
- **Imagens Docker:** `api/Dockerfile` (contexto na raiz do repositório, por causa do `.editorconfig`; publica só para a arquitetura da imagem, então o SkiaSharp não leva os binários de Windows e macOS; cerca de 400 MB) e `web/Dockerfile` (Next em modo standalone, ligado só no build da imagem por `CLIO_STANDALONE=1`; cerca de 300 MB). As duas rodam sem root. O CI compila as três imagens e sobe a da API contra um Postgres vazio: `--migrar` e depois `/health/pronto`.
- **Release:** `Clio.Api --migrar` aplica as migrações e sai. É o passo de release antes de a nova versão receber tráfego; a API nunca migra o banco sozinha ao subir.
- **Saúde:** `/health/vivo` (só o processo, para o orquestrador reiniciar) e `/health/pronto` (com o banco, para receber tráfego). `/health` continua igual a `/health/pronto`.
- **Backups** (`infra/backup`, imagem `postgres:17-alpine` com `aws-cli`):
  - `backup`: `pg_dump` no formato custom, com SHA-256 ao lado, enviado a um bucket **privado** (nunca o das imagens, que é público) e limpeza dos que passaram de `BACKUP_DIAS_RETENCAO` (30). Agendar 1x por dia; sai com erro se falhar.
  - `restaurar [arquivo|ultimo]`: confere o SHA-256 e restaura num banco **vazio** (`CLIO_BANCO_DESTINO`); recusa um banco com tabelas.
  - `ensaiar`: restaura o último backup num Postgres temporário dentro do próprio container e compara com a origem, tabela a tabela. Repetir todo mês.
  - **Ensaio feito em 2026-12-21** contra o banco de dev, com o SeaweedFS no lugar do R2: backup de 124 KB, restaurado em 1 s, 39 tabelas e 502 linhas iguais à origem. `restaurar` também foi testado num banco vazio (chegou à última migração) e recusou um banco com tabelas.
- **Falta para o beta:** escolher o host (T3, T4) e o domínio; criar o bucket de backups e o token do R2; verificar o domínio no Resend; agendar o backup diário e o ensaio mensal no host; primeiro deploy.

## 8. Segurança e LGPD
- HTTPS em tudo; segredos em variáveis de ambiente ou num cofre do provedor, nunca no repositório.
  - *Implementado na 1.15:* além das variáveis de ambiente, a API lê um arquivo por segredo de `/run/secrets` (o padrão dos secrets do Docker; outra pasta em `Segredos:Pasta`): `/run/secrets/Autenticacao__Jwt__Chave` vira `Autenticacao:Jwt:Chave`. Fora do dev e dos testes, a API não sobe com a chave JWT pública de desenvolvimento nem com o e-mail apontando para o Mailpit (sem TLS, sem usuário e senha ou com remetente `.local`), e lista na partida tudo o que falta configurar.
  - *Chaves do Data Protection (1.15):* ficam no Postgres (tabela `chaves_protecao_dados`), com o nome de aplicação `clio`. Um deploy ou uma segunda instância não invalida os links de e-mail já enviados.
  - *Proxy (1.15):* `X-Forwarded-For` e `X-Forwarded-Proto` só valem vindos de loopback ou das redes em `Proxy:RedesConfiaveis` (CIDR, por exemplo a rede interna do Docker onde roda o web). `Proxy:LimiteSaltos` (1) diz quantos proxies confiáveis contar a partir da direita.
  - *Conexão (1.15):* sem criptografia GSS (Kerberos) por padrão, porque a imagem Linux não tem a biblioteca e o Npgsql registraria um erro a cada conexão; o TLS segue pelo `SslMode` da connection string.
- Hash de senha do Identity, bloqueio por tentativas, verificação de e-mail.
- Rate limiting, CORS restrito, cabeçalhos de segurança no front, sanitização de markdown.
- Endpoints de **exportação** e **exclusão** de dados desde a fase 1.
- Região dos dados: se o banco ficar fora do Brasil, declarar a transferência internacional na política de privacidade.
- Logs e erros sem dados pessoais.
- *Observabilidade (1.15):* OpenTelemetry com traces de HTTP (menos `/health`), das chamadas externas e do Npgsql, e métricas de ASP.NET Core, HttpClient, runtime e Npgsql. Nada sai do processo até `OTEL_EXPORTER_OTLP_ENDPOINT` ser configurado (qualquer backend OTLP: Grafana Cloud, Honeycomb, um coletor próprio). Em produção, os logs vão para o console em JSON (`appsettings.Production.json`), que todo host coleta. A query string das URLs sai redigida nos traces.
- *Termos e privacidade (1.15):* páginas `/termos` e `/privacidade`, públicas, com a versão datada em `web/src/lib/legal.ts`. **Rascunho:** falta preencher quem responde pelo Clio e o e-mail de contato (até lá, as páginas mostram um aviso) e revisar o texto, de preferência com alguém da área jurídica. A política cita os fornecedores (hospedagem, R2, Resend, Google), os cookies (só os de sessão e o do tema), o que fica no aparelho (1.14), a retenção dos backups (30 dias) e os direitos da LGPD apontando para as telas que já os atendem.

## 9. Decisões técnicas em aberto

| # | Decisão | Opções | Recomendação inicial |
|---|---|---|---|
| T1 | Emissão de tokens | JWT + refresh próprios · OpenIddict (OIDC completo) | ✅ **Decidido:** JWT (HS256) + refresh rotativo próprios ([§3.3](#33-autenticação-e-autorização)). Migrar para OpenIddict se surgir necessidade de OIDC (terceiros) |
| T2 | Jobs | Hangfire · Quartz.NET | Hangfire (painel embutido, armazenamento em Postgres) |
| T3 | Hospedagem de produção | VPS · Azure · Neon + container | Decidir com os dados do beta |
| T4 | Web junto da API ou na Vercel | | Vercel no beta; reavaliar o custo comercial |
| T5 | Provedor de e-mail | Resend · Amazon SES · Brevo | ✅ **Decidido (1.15):** Resend, por SMTP (`smtp.resend.com:587`, STARTTLS, usuário `resend`, chave da API como `Email:SmtpSenha` em segredo). Gratuito até 3.000 e-mails/mês. Falta verificar o domínio (SPF e DKIM) quando ele existir |
| T6 | Motor de busca dedicado | Postgres · Meilisearch | Postgres até que se prove insuficiente |
| T7 | Biblioteca de imagem | SkiaSharp · NetVips · ImageSharp | ✅ **Decidido:** SkiaSharp (MIT), na 1.9 ([§3.6](#36-imagens-r2)) |
