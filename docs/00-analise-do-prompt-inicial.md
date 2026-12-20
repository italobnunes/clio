# Análise do prompt inicial

Revisão de `doc-criacao-inicial/prompt-app-clio-inicial.pdf`. A seção 12 (stack) ficou de fora de propósito; os pontos técnicos que aparecem em outras seções só entram aqui quando afetam o produto.

Gravidade: **Alta** = quebra uma funcionalidade ou gera retrabalho estrutural · **Média** = ambiguidade que vai virar bug ou decisão improvisada · **Baixa** = polimento.

Cada item diz onde a correção foi aplicada na nova documentação (`docs/`) ou se virou uma decisão em aberto ([09-decisoes-pendentes.md](09-decisoes-pendentes.md)).

---

## 1. Problema de formato (o mais importante)

| # | Problema | Gravidade |
|---|---|---|
| F1 | **Um único prompt gigante para um gerador (Lovable, v0, Bolt…).** Mesmo com a seção 13 de fases, esses geradores tendem a construir tudo de uma vez ou a perder detalhes no meio do texto. Especificação de produto, design system, modelo de dados, regras de negócio e roadmap estão misturados. | Alta |
| F2 | Não existe uma "fonte da verdade" que se possa editar: se uma regra muda, ela precisa ser caçada em vários pontos (ex.: os nomes dos status aparecem de três formas diferentes). | Média |

**Correção:** a documentação foi separada em arquivos por assunto (`docs/01` a `docs/09`). Os prompts de construção passam a ser **derivados** desses arquivos, um por fase, depois que a stack for definida.

---

## 2. Erros e contradições

| # | Onde (original) | Problema | Gravidade | Correção |
|---|---|---|---|---|
| E1 | §2.1, §4, §5 | **Os status têm três nomenclaturas:** UI "Em curso · Desejados · Concluídos · Abandonados", dados `quero / em_andamento / concluido / abandonado`, fluxo "Desejado → Em curso". | Média | Glossário único em [04](04-dominio-e-regras.md#11-status) |
| E2 | §2 | **A aba "Buscar" duplica o campo de busca fixo** no topo de Biblioteca, Catálogo e Fórum (com atalho `/` e Ctrl+K). Duas formas de fazer a mesma coisa ocupam um dos 5 espaços da barra inferior. | Média | Proposta em [03](03-navegacao-e-telas.md#1-abas): busca global (sem aba própria), e a aba vira "Início/Feed" ou some → decisão D3 |
| E3 | §2.1 | **"Listas" é a quinta aba *dentro de cada acervo*, mas é "transversal aos três acervos".** As duas coisas não podem ser verdade ao mesmo tempo. | Média | Listas sobem para o nível da Biblioteca ([03](03-navegacao-e-telas.md#21-biblioteca-de-alexandria)) |
| E4 | §1.3, §7, §10.3 | **Ícones repetidos:** a *coroa de louros* aparece como favoritar, conquista, moldura de nível, pódio de ranking e no próprio logo. O *pergaminho selado* serve tanto para "salvar na estante" quanto para "conteúdo com spoiler". E "pergaminho" ainda aparece em "Rolos de Pergaminho" e "Pergaminho do Tempo". | Média | Novo mapa de ícones, um significado por símbolo ([02](02-identidade-visual.md#4-iconografia)) |
| E5 | §4 `obras.streamings[]` vs §10.1 | **Streaming foi modelado na obra, mas a métrica é "onde *o usuário* consumiu".** Isso é um atributo do registro de consumo, não da obra (e a disponibilidade num serviço muda com o tempo e o país). | Alta | `onde_consumiu` no ciclo de consumo ([07](07-modelo-de-dados.md)) |
| E6 | §4 `registros` | **Um registro por obra com uma única `data_inicio/data_fim` + `contagem_repeticoes`.** Releituras e reassistidas perdem o histórico, o Pergaminho do Tempo não consegue mostrar a segunda leitura e as estatísticas anuais ficam erradas. | Alta | Separar **Registro** (relação usuário↔obra) de **Ciclo** (cada leitura/assistida) ([04](04-dominio-e-regras.md#12-ciclos-releituras-e-reassistidas)) |
| E7 | §5 | O fluxo é linear (Desejado → Em curso → Concluído), mas o caso mais comum de um usuário novo é **registrar algo que já terminou no passado** (Concluído direto, com data aproximada). Também não está prevista a volta Concluído → Em curso (reler). | Alta | Máquina de estados completa ([04](04-dominio-e-regras.md#13-transições)) |
| E8 | §7 | **"Marcar spoiler é obrigatório em tópicos vinculados a uma obra"**, lido ao pé da letra, sela *todos* os tópicos de obra e esconde *todos* os títulos, o que torna a aba "Discussões" inutilizável. O que se queria provavelmente era: *declarar* se tem spoiler é obrigatório. | Alta | Escolha explícita obrigatória (sim/não) ([04](04-dominio-e-regras.md#3-bloqueador-de-spoiler)) |
| E9 | §7 | "Revelar automaticamente em obras que concluí" (padrão ligado) e "Sempre ocultar" foram descritos como duas opções independentes, mas se contradizem. | Baixa | Uma única configuração com 3 valores |
| E10 | §10.2 | **O selo "Aclamado pelo Clarim de Clio" vem da nota pessoal 5 estrelas, mas aparece "na página da obra".** Na página pública da obra ele parece um selo da comunidade. Além disso, "aclamar" também é o nome de uma reação do fórum. | Média | O selo é pessoal e só aparece no contexto do usuário; a reação muda de nome ([04](04-dominio-e-regras.md#5-avaliação--o-clarim-da-fama)) → D7 |
| E11 | §10.3 anti-abuso | "Obras curtas têm peso proporcional (páginas/minutos), **não contagem unitária**" bate de frente com rankings que são contagem: "mais livros lidos no ano". | Média | Separar rankings de contagem e de volume ([06](06-gamificacao.md#3-rankings)) |
| E12 | §13 Fase 2 | **O Catálogo (fase 2) depende de dados da comunidade** ("em alta", "melhores avaliados", "listas públicas em destaque"), mas perfil público, privacidade em camadas e o social só chegam na fase 3. Na fase 2 esses trilhos não têm de onde tirar dados. | Alta | Roadmap reordenado ([08](08-roadmap.md)) |
| E13 | §13 Fases 1–4 | **A integração com catálogo externo (TMDB/Google Books/Open Library) ficou para a fase 4.** Até lá o usuário digita à mão título, capa, páginas, temporadas e episódios de cada obra, o que inviabiliza a adoção. E como "obras manuais não pontuam até validação", nada criado nas fases 1–3 conta para ranking. | Alta | Catálogo externo sobe para a fase 1 (com o cadastro manual como fallback obrigatório) |
| E14 | §13 Fase 2 | "Tags de streaming" estão na linha da §11 (Cadastro de obras), mas foram definidas na §10.1. | Baixa | Reposicionado |
| E15 | §13 Fase 4 | **A exportação de dados ficou para a fase 4**, mas a exclusão de conta está na fase 1. Pela LGPD (art. 18) a portabilidade é um direito do titular, e exportar é barato. | Média | Exportação vai para a fase 1 |
| E16 | §1.1 / §2 | **Contraste:** o subtítulo funcional em `--marble-500` sobre papiro tem **1,87:1**, ilegível (o mínimo AA é 4,5:1). Justamente o texto que "impede o usuário de se perder" fica invisível no modo claro. | Alta | Usar `--ink-600` (6,57:1) no claro ([02](02-identidade-visual.md#22-contraste-verificado)) |
| E17 | §12 | **O texto do documento diz que `--gold-700` resolve o dourado sobre papiro, mas dá 3,38:1**, o que reprova AA para texto normal. | Média | Novo token `--gold-ink #7A6010` (5,04:1) |
| E18 | §1.1 | **As cores de estado reprovam no escuro:** terracota 3,02:1 e verdigris 3,75:1 sobre `--midnight-900`. Os status "Em curso" e "Desejado" não têm cor. | Média | Variantes para o escuro e as duas cores que faltavam ([02](02-identidade-visual.md#12-estados)) |
| E19 | §1.1 | Divisor `--marble-300` sobre papiro tem 1,22:1, e um filete de 0,5px some em telas 1x. | Baixa | Divisor em `--papyrus-edge`, 1px |
| E20 | §1.1, §7, §10.1 | Vários tokens só existem para o escuro: o painel de spoiler (`--midnight-700`), o heatmap (`midnight-700 → gold-500`) e o Pergaminho do Tempo. Falta o equivalente no claro. | Baixa | Tabela de tokens semânticos por tema |

---

## 3. Lacunas (o que falta)

### 3.1 Produto e estratégia
| # | Lacuna | Gravidade |
|---|---|---|
| L1 | **Não há visão de produto:** público-alvo, problema, diferencial em relação a Skoob, Goodreads, Letterboxd, TV Time, Trakt e Serializd, métricas de sucesso e modelo de negócio (gratuito? premium?). | Alta |
| L2 | **Falta onboarding e importação.** Quem chega já tem anos de histórico em outros apps. Sem importar CSV de Goodreads, Skoob, Letterboxd ou TV Time a barreira de entrada é enorme. Também não há primeiro acesso (meta anual, interesses). | Alta |
| L3 | Falta a parte legal: termos de uso, política de privacidade (LGPD), idade mínima, o que acontece com posts do fórum quando a conta é excluída e responsabilidade sobre conteúdo gerado por usuários (Marco Civil). | Alta |
| L4 | **Risco de marca:** "Clio" já é uma marca conhecida (software jurídico Clio, Renault Clio, prêmio publicitário Clio Awards). É preciso verificar o registro no INPI nas classes 9/41/42 antes de investir em identidade. | Média |

### 3.2 Telas que são citadas mas nunca especificadas
| # | Tela | Citada em |
|---|---|---|
| L5 | **Página da obra**, a tela central do app | §6 (gráfico de ritmo), §7 (linha do tempo de anotações), §9 (aba Discussões), §10.2 (selo) |
| L6 | Página de pessoa (autor, diretor, criador) | §10.3 ("acessível a partir da página do autor/diretor") |
| L7 | Perfil público de outro usuário, página de lista, central de notificações, configurações, painel de moderação | §3, §8, §9 |

### 3.3 Domínio e regras
| # | Lacuna | Gravidade |
|---|---|---|
| L8 | **Séries em andamento:** uma série com nova temporada anunciada não está "concluída" nem "em curso". Falta o estado "Em dia / aguardando temporada", essencial para quem acompanha séries. Também não está dito o que acontece quando o total de episódios aumenta. | Alta |
| L9 | **Duração de episódio não existe no modelo**, mas "horas assistidas (somando episódios)" e o ranking "mais horas" dependem dela. | Alta |
| L10 | **Pessoas (autores, diretores) são um array de texto (`criadores[]`)**, sem identidade nem papel. "Top autores vs. top diretores", "maior leitor de um autor" e a página de pessoa não funcionam assim. | Alta |
| L11 | **Gêneros em texto livre.** Os filtros, a "Coroa do Explorador (10 gêneros)", a "Coroa da Verdade (não-ficção)" e o ranking por gênero precisam de uma taxonomia controlada. | Média |
| L12 | **Franquias e sagas** ("maior fã de uma série/franquia") não estão modeladas. **Adaptações** usam uma FK única (`obra_relacionada_id`), mas um livro pode ter várias adaptações. | Média |
| L13 | **Edições de livro** têm números de páginas diferentes. Falta um total de páginas por usuário/ciclo, além da conversão para audiolivro (minutos) e e-book (%), sem a qual "páginas lidas" deixa de ser medível. | Média |
| L14 | Não existe um status de **pausa**: abandonar e pausar são intenções diferentes. | Baixa |
| L15 | Não há tabela de **eventos de status** ("transições registradas em data", §5). | Média |
| L16 | **Meta anual**: é um total ou por acervo? Conta obras, páginas ou horas? A Clepsidra depende disso. | Média |
| L17 | **Nota da comunidade e "em alta"**, se os registros são privados por padrão. Pode agregar de forma anônima? Precisa estar escrito na política de privacidade. | Alta |
| L18 | **Quem valida obras criadas por usuários?** "Não pontuam até validação" pressupõe um fluxo que não existe: status da obra, fila de moderação, mesclagem de duplicatas. Detectar duplicata por título + ano é fraco (títulos traduzidos); faltam IDs externos (ISBN, TMDB). | Alta |
| L19 | Listas: falta a entidade "**listas salvas** por outros usuários" (da qual a Coroa do Curador depende), além do token do link secreto. `ordem_manual` não tem significado claro. | Média |
| L20 | **Notificações:** não há canal (no app, push, e-mail), entidade nem preferências. | Média |
| L21 | Papéis: não existe "admin" nem um campo de papel no perfil. Também faltam suspensão (com prazo), recurso e a regra para troca de username, que quebra as menções. | Média |
| L22 | Grafo social: não existe "seguir". É uma decisão de produto que afeta o feed e as ligas. | Média |
| L23 | Escopo de mídia: anime, minissérie, documentário, HQ/mangá e audiolivro. Onde entram? | Média |

---

## 4. Melhorias e riscos de produto

| # | Sugestão |
|---|---|
| M1 | **Reduzir a gamificação no lançamento.** Ligas mensais, desafios sazonais, 4 tipos de ranking e XP com 6 níveis formam um produto à parte. Além disso, rankings de quantidade incentivam consumo apressado e trapaça, o que contradiz o tom "contemplativo". Proposta: Coroas pessoais primeiro, rankings depois e com poucos tipos ([06](06-gamificacao.md)). |
| M2 | **XP por "participação construtiva no fórum" e por anotação** convida spam. É melhor dar XP por reação *recebida*, com teto diário. |
| M3 | O nível **"Analista"** quebra o tema clássico. Sugestões: *Erudito* ou *Filósofo*. "Musa" como topo funciona. |
| M4 | **Coroas com condições vagas:** "Coroa do Tempo: maratonar uma série histórica" (o que é maratonar? como saber que é histórica?). Toda coroa precisa de uma regra computável. |
| M5 | Nomenclatura: "**Projeções**" (filmes) é anacrônico num tema clássico. Alternativa: *Anfiteatro* ou *Teatro*. Hoje o tema mistura Grécia (Clio, clepsidra), Egito helenístico (Alexandria) e Roma (Fórum, Clarim); isso é aceitável como "antiguidade clássica", mas que seja uma escolha consciente. |
| M6 | **Progresso de filme por minuto** tem pouco valor (a maioria assiste de uma vez). Melhor deixar opcional e fazer do "Assisti" com um toque o caminho principal. |
| M7 | **A proteção de spoiler contextual** (anotação à frente do seu progresso) é o diferencial mais forte do documento. Vale estendê-la aos tópicos do fórum (âncora opcional "até T2E05") e aos spoilers cruzados de adaptação (o livro dá spoiler do filme). |
| M8 | O **ritual de encerramento** é ótimo. Vale incluir um "como você se sentiu" (tags rápidas) e a pergunta "onde consumiu", que alimenta as estatísticas sem fricção. |
| M9 | O **registro rápido** está ausente: o fluxo mais frequente é "atualizar progresso". Merece um atalho global (botão flutuante de pena ou widget "continuar"). |
| M10 | Quando os registros são privados, "**obra favorita fixada**" e "**favorito**" no registro se sobrepõem. Unificar. |
| M11 | **Estados vazios** ilustrados estão bem pensados. Faltam estados de erro e de offline. |
| M12 | Definir os limites de texto (bio, resenha, tópico) e a política de edição (histórico de edição visível no fórum?). |

---

## 5. O que está muito bom e deve ser mantido

- A regra "título temático + subtítulo funcional + aria-label funcional": tematiza sem confundir.
- O ouro "escasso e cerimonial", uma regra de uso de cor clara e fácil de cobrar.
- Privacidade conservadora por padrão e rankings opt-in.
- Moderação tratada como requisito, e não como extra.
- O cadastro manual como caminho obrigatório e a integração externa como upgrade (só a ordem das fases estava errada).
- A âncora de progresso nas anotações e a proteção de spoiler contextual.
- Anti-abuso pensado desde o início.
