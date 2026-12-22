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
- [x] Confirmar os termos de TMDB e Open Library (D12). Google Books fica para quando entrar.
- [ ] Criar a chave do TMDB (D12)
- [ ] Verificar a marca "Clio" (INPI) e o domínio
- [ ] Versionar o logo original em `assets/logo/` e vetorizar a versão monoline
- [ ] Protótipo navegável das telas-chave: Biblioteca, Página da obra, atualizar progresso, ritual de encerramento
- [x] Rascunho de termos de uso e política de privacidade (1.15: `/termos` e `/privacidade`; falta o responsável, o contato e uma revisão jurídica)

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

### Entregas da fase 1, em ordem
A tabela acima diz **o que** entra. As entregas abaixo dizem **em que ordem** construir. Cada uma termina em algo usável e testável e cabe num commit ou numa sequência curta de commits.

**Vale para todas (definição de pronto):**
- As regras de negócio e de acesso têm testes de integração na API ([07 · Requisitos de acesso](07-modelo-de-dados.md#requisitos-de-acesso-sem-tecnologia)).
- As telas funcionam nos dois temas, por teclado e no mobile, e usam os nomes temáticos com o descritor funcional ([03](03-navegacao-e-telas.md#regra-de-nomenclatura-mantida-do-original)).
- O CI está verde, os tipos do web foram regenerados (`pnpm api:gen`) e os docs foram atualizados quando a regra mudou.

| # | Entrega | Inclui | Depende de | Pronto quando |
|---|---|---|---|---|
| 1.1 ✅ | **Casca do app** | Navegação (barra inferior no mobile, lateral no desktop): Biblioteca, Catálogo, ＋ Registrar, Perfil; o Fórum fica oculto. Rotas protegidas (`/entrar?destino=`). Header com o gatilho da busca global (`/`, Ctrl/Cmd+K). Tema claro/escuro/sistema salvo em `preferencias`. Base de componentes (shadcn/ui com os tokens do Clio). Telas de erro e de estado vazio. | Autenticação ✅ | Uma pessoa logada navega pelas abas vazias, com estados vazios temáticos. Sem sessão, vai para `/entrar` e volta para onde estava. |
| 1.2 ✅ | **Obras: modelo e cadastro manual** | `obra`, `temporada`, `pessoa`/`obra_pessoa`, `genero`/`obra_genero` e `ids_externos` ([07](07-modelo-de-dados.md#catálogo)). Cadastro manual dos 3 acervos (série com temporadas e episódios). Checagem de duplicatas por ID externo e por título + ano. `status_validacao` (obra criada por usuário fica `pendente`, visível só para quem a criou). Página da obra com o cabeçalho. | 1.1 | Dá para cadastrar um livro, um filme e uma série, a duplicata é avisada antes de criar, e a página da obra mostra os dados. |
| 1.3 ✅ | **Busca global (local)** | Busca em tela cheia sobre o catálogo local e a minha biblioteca, com full-text + trigram + unaccent (tolera acento e erro de digitação). *Feito com normalização + trigramas, sem full-text (ver [10 §3.4](10-stack-e-arquitetura.md#34-dados)); o grupo "minha biblioteca" entra com os registros (1.4/1.6).* Resultados agrupados, buscas recentes, "Cadastrar manualmente" quando não acha. Interface `ICatalogoExterno` já no lugar, com o fallback "só local". | 1.2 | Buscar "dom casmurro", "Dom Casmurro" ou "dom casmuro" encontra a obra. Sem fonte externa configurada, a busca funciona só com o local. |
| 1.4 ✅ | **Registro, ciclos e status** | `registro`, `ciclo` e `evento_status`, com todas as transições de [04 §1.3](04-dominio-e-regras.md#13-transições): concluir direto com data aproximada, abandonar com motivo, retomar, ler/assistir de novo (novo ciclo). `Idempotency-Key` nas escritas. Na página da obra: adicionar à biblioteca, trocar status e ver o histórico de ciclos. *Entra na biblioteca só como desejado, em curso ou concluído. "Tirar da biblioteca" apaga ciclos e histórico. `Idempotency-Key` também no cadastro de obra (ver [10 §3.2](10-stack-e-arquitetura.md#32-convenções-da-api)).* | 1.2 | A máquina de estados inteira está coberta por testes, incluindo transições inválidas, e reler cria o 2º ciclo sem perder o 1º. |
| 1.5 ✅ | **Progresso** | Modos por acervo ([04 §2](04-dominio-e-regras.md#2-progresso-por-acervo)): páginas com total editável por ciclo, % e minutos para livro; T/E com "+1 episódio" e "temporada inteira" para série; "Assisti" e minuto para filme. `historico_progresso` com delta normalizado. Atualizar um `desejado` o move para `em_curso`; chegar ao fim oferece a conclusão. Marca "em dia" para séries. Gráfico de ritmo na página da obra. *O progresso vai como posição absoluta (`POST /v1/registros/{id}/progresso`, com `Idempotency-Key`); o gráfico mostra o ciclo atual e tem tabela como leitura alternativa. Episódio novo numa série em dia reabre o mesmo ciclo (ver [04 §2](04-dominio-e-regras.md#2-progresso-por-acervo)).* | 1.4 | Ler um livro de ponta a ponta e assistir uma série episódio a episódio geram histórico correto, e a série fica "em dia" ao alcançar o último episódio lançado. |
| 1.6 ✅ | **Biblioteca de Alexandria e ＋ Registrar** | Seletor de acervo (aberto a novos acervos), abas de status, grade de capas e lista compacta, filtros (gênero, nota, onde consumiu, período). Faixa "Continue de onde parou" com progresso rápido. Aba ＋ Registrar: buscar e adicionar, ou atualizar algo em curso. *`GET /v1/biblioteca` devolve uma aba por vez, com a contagem de todas e os gêneros e anos do acervo. Os filtros de nota e onde consumiu ficam para a 1.8, quando esses dados passam a existir (ver [03 §2.1](03-navegacao-e-telas.md#21-biblioteca-de-alexandria)).* | 1.3, 1.5 | A biblioteca é a tela inicial e permite gerir o acervo sem abrir a página de cada obra. |
| 1.7 ✅ | **Anotações e spoiler** | Anotações "durante" (ancoradas na posição normalizada) e "final" (uma por ciclo). Markdown básico, contador e limites [D13]. Marca de spoiler com o selo de lacre e o modo global (`auto_concluidas`, `sempre_ocultar`, `nunca_ocultar`). Proteção contextual pelo progresso. Na fase 1, a visibilidade é só privada (a pública chega com o perfil público, fase 3). *Selo calculado pela API; o modo de spoiler fica em Configurações › Leitura. A proteção contextual aparece sobretudo na releitura (ver [04 §3](04-dominio-e-regras.md#3-bloqueador-de-spoiler)).* | 1.5 | A linha do tempo de anotações aparece na página da obra, e uma anotação à frente do progresso atual fica selada. |
| 1.8 ✅ | **Ritual de encerramento e avaliação** | Sequência pulável ao concluir ([04 §1.4](04-dominio-e-regras.md#14-ritual-de-encerramento)): estrelas de 0,5 a 5, resenha final, data de término e onde consumiu (`tag_consumo` padrão e do usuário). Selo pessoal "Aclamado" para nota 5. Favoritar com a lucerna. Ainda sem a animação de coroa. *Onde consumiu ficou como lista de nomes no ciclo, sem tabela própria. A biblioteca ganhou os filtros de nota, onde consumiu e favoritas ([04 §1.4](04-dominio-e-regras.md#14-ritual-de-encerramento)).* | 1.7 | Concluir uma obra passa pelo ritual, cada passo pode ser pulado e os dados aparecem no registro. |
| 1.9 ✅ | **Capas e imagens** | Armazenamento S3-compatível (R2 em produção; em dev, um serviço no compose: SeaweedFS ou Garage, decidir na entrega). Upload por URL assinada, validação de tipo e tamanho, variantes redimensionadas [T7]. Capa no cadastro manual e avatar. Capas externas ficam como URL de origem. | 1.2 | Uma obra manual ganha capa, que aparece na biblioteca e na página da obra em tamanhos adequados. *SeaweedFS em dev e SkiaSharp para as variantes. A URL de origem das capas externas ficou para a 1.10, que é quando elas passam a existir ([10 §3.6](10-stack-e-arquitetura.md#36-imagens-r2)).* |
| 1.10 ✅ | **Catálogos externos** | Adaptadores TMDB (filmes, séries com temporadas e episódios) e Open Library (ISBN). Ao escolher um resultado, a obra é gravada localmente. Resiliência (retry, timeout, circuit breaker), cache curto e atribuição exigida pelos termos. | 1.3 · **D12** (termos e chaves) | Buscar uma obra inexistente no banco traz resultados externos, e escolher um cria a obra completa (a série vem com as temporadas). *Google Books ficou para depois. A obra importada nasce validada. Atualizar os dados do TMDB antes de 6 meses entra nos jobs da 1.15 ([10 §3.5](10-stack-e-arquitetura.md#35-catálogos-externos-d12)).* |
| 1.11 ✅ | **Pergaminho do Tempo e Clepsidra mínima** | Linha do tempo dos ciclos concluídos (com releituras e selo "releitura"), carregada por ano, com filtro por acervo. `meta` anual por acervo. Total do ano por acervo. Cálculos no fuso do perfil (NodaTime). | 1.8 | Os ciclos concluídos aparecem no ano certo no fuso do usuário, e a meta mostra o progresso. *Sem NodaTime por enquanto: as datas dos ciclos já são do calendário da pessoa, e só o "hoje" depende do fuso, resolvido com `TimeZoneInfo` (IDs IANA) em `Calendario` ([10 §3.4](10-stack-e-arquitetura.md#34-dados)).* |
| 1.12 ✅ | **Perfil e Configurações** | Perfil básico (nome, avatar, fuso horário). Configurações: conta (e-mail, senha, logins vinculados), spoilers, meta anual e tema. Exportar dados (CSV e JSON) e excluir conta como jobs (Hangfire [T2]), com aviso por e-mail. | 1.9, 1.11 | Uma pessoa baixa todos os seus dados e consegue excluir a conta; os dados pessoais somem de fato. *A exclusão é imediata, sem carência; contas sem senha confirmam por um link enviado ao e-mail (ver [04 §8](04-dominio-e-regras.md#8-privacidade)). O arquivo exportado fica no banco por 7 dias.* |
| 1.13 ✅ | **Museion (catálogo da fase 1) e onboarding** | Trilhos "Continue de onde parou" e "Lançamentos". Onboarding: adicionar rapidamente 5 obras marcantes (concluir direto com data aproximada), meta anual e tema. A importação de outros apps fica para a fase 2. | 1.6, 1.10 | Uma conta nova sai do onboarding com a biblioteca já povoada. *Lançamentos só de filmes e séries (TMDB): a Open Library não tem um feed confiável. Ver [03 §2.3](03-navegacao-e-telas.md#23-museion-catálogo) e [§2.10](03-navegacao-e-telas.md#210-onboarding--l2).* |
| 1.14 ✅ | **Instalável e offline mínimo** | Manifesto e service worker (escrito à mão em `public/sw.js`, sem Serwist: o plugin dele para Next depende do webpack e o projeto compila com Turbopack), cache do acervo para leitura, fila offline de progresso em IndexedDB com `Idempotency-Key` [D20]. | 1.5, 1.6 | Sem rede, a biblioteca abre e uma atualização de progresso é enviada ao voltar a conexão, sem duplicar. |
| 1.15 | **Prontidão para o beta** | Hospedagem [T3, T4] e e-mail transacional [T5]. Job que atualiza as obras do TMDB antes de 6 meses (termos da D12). Chaves do Data Protection persistidas, chave JWT em cofre, `KnownNetworks` do proxy. Backups diários com restauração testada. Observabilidade. Termos e política de privacidade publicados. Login com Apple, se houver conta Apple Developer. | Todas · termos (fase 0) | Um ambiente de produção recebe as primeiras pessoas do beta, e uma restauração de backup já foi ensaiada. |

**1.15 em andamento.** *Feito (2026-12-21), sem depender do host:* job de atualização do TMDB, chaves do Data Protection no Postgres, segredos em arquivo, proxy confiável por configuração, OpenTelemetry e logs em JSON, health checks separados, e-mail pelo Resend (T5) com checagem de produção, imagens Docker da API e do web, `--migrar` como passo de release, backups com ensaio de restauração feito, e o rascunho dos termos e da política de privacidade ([10 §7 e §8](10-stack-e-arquitetura.md#7-ambientes-e-hospedagem)). *Falta:* escolher o host (T3, T4) e o domínio, criar as contas e os segredos (R2, Resend, token do TMDB de produção), preencher o responsável e o contato dos termos, agendar backup e ensaio no host e fazer o primeiro deploy. O login com Apple fica de fora até haver conta Apple Developer.

**Paralelismo possível:** 1.9 pode correr junto de 1.4–1.8, e 1.10 pode entrar em qualquer momento depois de 1.3, assim que a D12 for resolvida. O resto segue a ordem, porque cada entrega usa a anterior.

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
