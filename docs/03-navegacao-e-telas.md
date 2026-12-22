# 03 · Navegação e telas

## Regra de nomenclatura (mantida do original)
Nome temático como rótulo principal **+** descritor funcional como apoio. Na tela: título temático com subtítulo funcional em `text-secondary`. O `aria-label` usa sempre o nome funcional simples. As abas usam o rótulo curto.

## 1. Abas

**Problema do original:** a aba "Buscar" duplicava o campo de busca fixo (E2). Decidido (✅ D3): a busca vira global e a aba dá lugar a "＋ Registrar".

| Aba | Título da tela | Subtítulo funcional | Função |
|---|---|---|---|
| **Biblioteca** | Biblioteca de Alexandria | Seu acervo | Acervo pessoal. **Tela inicial.** |
| **Catálogo** | Museion (✅ D5) | Descobrir obras | Descoberta por trilhos |
| **＋ Registrar** (central) | n/a | Registrar / atualizar | Ação rápida: buscar uma obra e adicionar, ou atualizar o progresso de algo em curso |
| **Fórum** | Fórum Romano | Comunidade | Discussões |
| **Perfil** | Perfil | Você | Clepsidra, Coroas, conta |

- **Busca global:** ícone no header de todas as abas mais atalho `/` ou Ctrl/Cmd+K no desktop. Abre uma busca em tela cheia (§2.4).
- Mobile: barra inferior. Desktop: barra lateral fixa.
- Até o Fórum existir, a aba dele não aparece: nada de "em breve" ocupando espaço.

## 2. Telas

### 2.1 Biblioteca de Alexandria
- **Seletor de acervo** no topo: Todos · Rolos de Pergaminho (livros) · Anfiteatro (filmes) · Crônicas (séries). O seletor deve aceitar novos acervos sem redesenho (Frisos, futuro).
- **Abas de status:** Em curso · Em pausa · Desejados · Concluídos · Abandonados. Séries em andamento que estão "em dia" aparecem em Concluídos com a marca "em dia".
- **Listas** é uma seção irmã dos acervos, não uma aba interna (corrige E3).
- Alternância entre grade de capas e lista compacta. Filtros: gênero, nota, onde consumiu, período.
- Modo de visualização alternativo: **Pergaminho do Tempo** (§2.2).
- Topo: faixa "Continue de onde parou", com os itens em curso e um botão de progresso rápido.
- *Implementado na 1.6:* todo o estado (acervo, aba, gênero, período, ordem, grade ou lista, página) fica na URL, então dá para compartilhar e o voltar desfaz um filtro. Sem aba escolhida, abre Em curso; se não houver nada em curso, abre a primeira aba com obras. A faixa "Continue de onde parou" aparece nas outras abas, porque a aba Em curso já é ela. **Período** é o ano em que terminou; sem término, o de início; sem datas, o de entrada na biblioteca. As opções de gênero e período são só as que existem no acervo escolhido. O progresso rápido é o painel da página da obra num diálogo; nele, chegar ao fim oferece "Concluir hoje", e a data aproximada fica na página da obra. Os filtros de nota, onde consumiu e favoritas entraram na 1.8. As capas entram com a 1.9 (até lá, título sobre o ícone do acervo).

### 2.2 O Pergaminho do Tempo
Linha do tempo vertical estilizada como pergaminho iluminado: uma faixa contínua (`timeline-band`) com filete dourado nas laterais. Mostra os **ciclos concluídos**, então releituras aparecem de novo e com a sua data (corrige E6). Cada entrada traz capa em miniatura, título em Cormorant, data, estrelas e um selo "releitura" quando for o caso. Marcadores de mês e ano em Cinzel, como cabeçalhos de capítulo. Carregamento incremental por ano. Filtro por acervo.

*Implementado na 1.11:* rota `/pergaminho` (atalho no seletor de exibição da Biblioteca, que leva o acervo junto), com acervo e ano na URL. Abre no ano mais recente com conclusões; "Continuar para 2019" traz o ano seguinte abaixo, e a lista de anos permite ir direto a um. Meses em ordem decrescente; o que só tem mês fica no fim do mês, e o que só tem ano fica num grupo "Em algum momento de 2019" no fim do ano. No mesmo dia, a releitura vem antes da leitura anterior. Selos "releitura" (livros), "reassistida" (filmes e séries) e "em dia" (série reaberta por novidade, que conta pela última vez que ficou em dia).

### 2.3 Museion (Catálogo)
O nome vem do *Museion* de Alexandria, a "casa das musas" que abrigava a Biblioteca. A aba continua com o rótulo curto "Catálogo" e o `aria-label` "Catálogo". Trilhos horizontais, cada um com "ver tudo". **A ordem depende da fase** (corrige E12):

| Trilho | Precisa de | Disponível a partir de |
|---|---|---|
| Continue de onde parou (personalizado, no topo) | registros do usuário | Fase 1 |
| Lançamentos | catálogo externo | Fase 1 |
| Por acervo (Rolos, Anfiteatro, Crônicas) · por gênero | taxonomia | Fase 2 |
| Adaptações (livro ↔ filme/série) | relação de adaptação | Fase 2 |
| Clássicos e premiados | curadoria / metadados | Fase 2 |
| Por onde assistir | dados de disponibilidade externos [D12] | Fase 2 |
| Em alta na comunidade · melhores avaliados | agregados anônimos [D8] | Fase 3 |
| Listas públicas em destaque | listas públicas | Fase 3 |

*Implementado na 1.13:* `/catalogo` mostra "Continue de onde parou" (o que está em curso, com progresso rápido, ou um convite para registrar) e "Lançamentos" (`GET /v1/museion/lancamentos`: filmes e séries intercalados). Cada lançamento mostra o status se já está na biblioteca; um clique abre a obra, trazendo-a da fonte se ainda não está no Clio. "Ver tudo" abre `/catalogo/lancamentos`, um acervo por vez (Filmes, Séries), com o acervo na URL. Sem o TMDB configurado, o trilho não aparece.

### 2.4 Busca (global)
Resultados agrupados: obras (catálogo local + externo), minha biblioteca, listas públicas, pessoas (autores/diretores), usuários e tópicos (estes dois a partir da fase 3). Filtros: tipo de mídia, gênero, ano, nota da comunidade, status no meu acervo. Buscas recentes e sugestões enquanto digita. Quando a obra não é encontrada: **"Cadastrar manualmente"**.

### 2.5 Página da obra ★ (não existia no original, L5)
É a tela mais importante do app.
- **Cabeçalho:** capa, título (Cormorant), título original, ano, pessoas com papel (autor/diretor/criador), gêneros, duração/páginas/temporadas.
- **Meu registro** (quando existe): status, progresso com atualização rápida, nota, favorito, histórico de ciclos ("lido 2×: 2019, 2025").
- **Gráfico de ritmo** do progresso (ciclo atual).
- **Minhas anotações:** linha do tempo das anotações "durante", ancoradas, e a resenha final em destaque.
- **Discussões** (fase 3): tópicos vinculados, com criação direta dali.
- **Relacionadas:** adaptações, mesma franquia, mesma pessoa.
- **Comunidade** (fase 3): nota média, resenhas públicas (com bloqueador de spoiler).
- Ações: adicionar à biblioteca, adicionar a uma lista, reportar dado incorreto.

### 2.6 Página de pessoa ★ (L6)
Autor, diretor ou criador: foto, obras por papel e "quanto você já consumiu desta pessoa". Pódio de ranking (fase 4, opt-in).

### 2.7 Página de lista ★
Capa, descrição, autor, itens com nota de curadoria, contador "você concluiu X de Y", salvar lista, reações.

### 2.8 Perfil
- **Meu perfil:** Clepsidra (estatísticas), Coroas, atalho para editar.
- **Perfil público de outro usuário** ★: mostra só o que ele liberou. Ações: bloquear e denunciar.
- **Prévia** "como os outros veem meu perfil".

### 2.9 Configurações ★
Conta (e-mail, senha, logins vinculados) · Perfil · Privacidade (toggles por seção, rankings) · Spoilers (§3 de [04](04-dominio-e-regras.md)) · Meta anual · Tema (claro/escuro/sistema) · Notificações (por tipo e canal) · Usuários bloqueados · Importar dados · Exportar dados · Excluir conta.

*Na fase 1 (entrega 1.12):* Perfil (nome de exibição e fuso horário; o avatar fica na tela de Perfil) · Conta (trocar e-mail com confirmação no novo endereço e aviso no antigo; trocar ou criar senha, encerrando as outras sessões; vincular e desvincular o Google) · Aparência · Leitura (spoilers) · Meta anual · Seus dados (exportar) · Excluir conta (diálogo que pede a senha; sem senha, envia um link de confirmação ao e-mail da conta). Os links de troca de e-mail e de confirmação da exclusão abrem em `/confirmar-novo-email` e `/confirmar-exclusao`, que não exigem sessão.

### 2.10 Onboarding ★ (L2)
1. Criar conta (com a declaração de idade: 16 anos ou mais).
2. "Você já usa outro app?" → importar (Goodreads, Skoob, Letterboxd, TV Time, Trakt: CSV) [D9].
3. Ou adicionar rapidamente 5 obras que marcaram você.
4. Meta anual por acervo (opcional, pode pular).
5. Tema.

*Implementado na 1.13 (sem o passo 2, a importação, que é da fase 2):* `/boas-vindas`, em três passos com o passo na URL: obras marcantes (busca local e externa; cada obra entra já concluída, com o ano como data aproximada; sugestão de 5, sem mínimo), meta anual e tema. "Pular tudo" e "Abrir minha biblioteca" marcam `perfis.onboarding_concluido_em` (`POST /v1/eu/onboarding/concluir`; `GET /v1/eu` devolve `onboardingPendente`). A conta nova chega lá quando abre a biblioteca vazia, uma vez só; contas criadas antes da 1.13 contam como já feitas.

### 2.11 Outras telas
Central de notificações · Painel de moderação (fase 3) · Regras da comunidade · Termos e privacidade · Erro e offline.

*Offline, implementado na 1.14:* `/offline` é a página de reserva do service worker, para quando não há rede e a página pedida ainda não foi guardada no aparelho. Em toda a área logada, um aviso discreto acima da navegação diz quando não há conexão, quantas atualizações de progresso esperam envio e quando foram enviadas, ou recusadas porque o registro mudou depois em outro lugar. Sem rede, salvar o progresso na obra ou na biblioteca mostra um aviso neutro em vez de erro. Ao sair da conta, o aparelho envia a fila e depois apaga as páginas guardadas e a própria fila.
