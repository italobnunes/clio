# 07 · Modelo de dados (conceitual)

> Modelo **conceitual**. A implementação física (PostgreSQL via EF Core, `snake_case`, extensões, datas em UTC e fuso do usuário) segue [10 §3.4](10-stack-e-arquitetura.md#34-dados). As tabelas de usuário do ASP.NET Identity se ligam a `perfil` por `usuario_id`.
> ★ = entidade ou campo novo em relação ao original · ✎ = alterado.

## Catálogo

**obra**: id, tipo (`livro | filme | serie`, **lista aberta**, ver [04 §10](04-dominio-e-regras.md#10-extensibilidade-de-acervos)), titulo, titulo_original, ano, capa, sinopse, duracao_min (filme), total_paginas (livro, edição de referência), ✎ status_validacao★ (`validada | pendente | rejeitada`), criada_por (usuário, nullable), ids_externos★ (ISBN, IDs de catálogo), franquia_id★ (nullable), created_at.
*Removido:* ~~streamings[]~~ (foi para o ciclo, E5) · ~~criadores[]~~ · ~~generos[]~~ · ~~obra_relacionada_id~~ · ~~temporadas JSON~~.
*Implementado na 1.9:* a capa é `obras.capa_versao` (uuid, nula sem capa), e o avatar, `perfis.avatar_versao`. A versão monta as URLs das variantes no armazenamento ([10 §3.6](10-stack-e-arquitetura.md#36-imagens-r2)). *Implementado na 1.10:* obras importadas guardam `obras.capa_origem` (URL da capa na fonte, usada direto e em tamanhos derivados da própria URL) e `obras.sincronizada_em` (quando os dados vieram da fonte; o TMDB pede atualização antes de 6 meses). Uma capa enviada (`capa_versao`) tem precedência. IDs externos: `tmdb` = `filme/N` ou `serie/N`; `open_library` = ID da obra (`OL27448W`).

**temporada** ★: obra_id, numero, titulo, total_episodios, duracao_media_episodio_min, data_lancamento.
*(Uma entidade em vez de JSON, para permitir "nova temporada disponível" e o cálculo de horas.)*

**situacao_publicacao** ★ (na própria obra, para séries e acervos futuros em série): `em_andamento | finalizada | cancelada | hiato`.

**pessoa** ★: id, nome, foto, ids_externos.
**obra_pessoa** ★: obra_id, pessoa_id, papel (`autor | diretor | criador | roteirista | elenco…`), ordem.

**genero** ★: id, slug, nome, pai_id (hierarquia opcional, ex.: Não-ficção → História).
**obra_genero** ★: obra_id, genero_id.

**franquia** ★: id, nome *(ex.: "Duna", "Senhor dos Anéis")*.
**obra_relacao** ★: obra_origem_id, obra_destino_id, tipo (`adaptacao | sequencia | spin_off | remake`).

> **Como está implementado (entrega 1.2).** Tabelas `obras`, `temporadas`, `pessoas`, `obra_creditos` (o `obra_pessoa` daqui), `generos`, `obra_generos` e `obra_ids_externos` (fonte + valor, únicos juntos; ISBN guardado sempre como ISBN-13). Enums gravados como texto em snake_case.
> - A obra guarda `titulo_normalizado` e `titulo_original_normalizado` para achar duplicatas ([04 §6](04-dominio-e-regras.md#6-cadastro-de-obras)).
> - Pessoas são reaproveitadas pelo nome normalizado. Homônimos viram a mesma pessoa até haver IDs externos (1.10) ou edição por moderação.
> - **Papéis por acervo:** cada acervo declara os seus (livro: autor, tradutor, ilustrador; filme: diretor, roteirista, elenco; série: criador, roteirista, elenco), no mesmo lugar que nomes e modos de progresso.
> - **Gêneros:** taxonomia fixa semeada pela migração, uma só para os três acervos, ainda sem `pai_id`.
> - Ficam para depois: capa (1.9), foto de pessoa, `franquia` e `obra_relacao`, título e data de lançamento da temporada no formulário.

## Consumo pessoal

**registro** ✎: id, usuario_id, obra_id, status (`desejado | em_curso | em_pausa | concluido | abandonado`), nota (0,5–5, nullable), favorito, em_dia★ (séries), created_at, updated_at.
*Único por (usuario_id, obra_id).* *Removido:* data_inicio, data_fim, contagem_repeticoes, progresso → foram para o ciclo.

**ciclo** ★: id, registro_id, numero (1ª, 2ª leitura…), data_inicio, data_fim (com precisão: `dia | mes | ano`), progresso_atual (na unidade do acervo), total_personalizado (páginas da edição), modo_progresso (`paginas | percentual | minutos | episodios`, lista aberta), em_dia_desde★ (data em que alcançou o último lançamento), onde_consumiu (tags), motivo_abandono, origem (`manual | importacao`), nota_ciclo (opcional, [D6]).

**evento_status** ★: registro_id, ciclo_id, de, para, em.
*Implementado na 1.4 (tabelas `registros`, `ciclos`, `eventos_status`):* datas guardadas no 1º dia do período, com a precisão ao lado (`inicio_data` + `inicio_precisao`, idem `fim`). `de` é nulo no evento de entrada na biblioteca. Todo registro tem ao menos um ciclo, criado já na entrada (um `desejado` tem o 1º ciclo sem datas). Ciclos anteriores ao atual estão sempre concluídos. Nota, favorito, progresso e onde consumiu entram nas entregas seguintes.

**historico_progresso** ✎: ciclo_id, em, valor, delta (unidade normalizada).
*Implementado na 1.5:* tabela `historico_progresso` com `registro_id`, `ciclo_id`, `em`, `modo`, `valor` (posição absoluta no modo da época) e `delta` (páginas, minutos ou episódios; nulo quando não dá para converter), com índices em `(ciclo_id, em)` e `(registro_id, em)`. Em `ciclos` entram `modo_progresso`, `progresso_atual`, `total_personalizado` e `em_dia_desde`; a migração preenche o modo dos ciclos que já existiam pelo tipo da obra.

**tag_consumo** ★: id, nome, usuario_id (null = tag padrão do sistema). *Exemplos: Netflix, cinema, físico, audiolivro.*
*Implementado na 1.8, de outro jeito:* não há tabela `tag_consumo`. `ciclos.onde_consumiu` é um `text[]` com os nomes. As tags padrão por acervo ficam no código (`OndeConsumiu.Padrao`), e as da pessoa saem dos ciclos dela. `registros` ganhou `nota numeric(2,1)` (nula), `favorito` e um índice em `(usuario_id, nota)`. Se um dia for preciso renomear ou apagar uma tag em todos os ciclos, uma tabela volta a fazer sentido.

**anotacao** ✎ (antes "comentarios"): id, ciclo_id, tipo (`durante | final`), texto, spoiler, ancora (unidade normalizada + rótulo, ex.: "T2E05"), visibilidade (`privada | publica`), created_at, updated_at. *Única do tipo `final` por ciclo.*
*Implementado na 1.7 (tabela `anotacoes`):* `registro_id` e `ciclo_id`, `ancora_modo` + `ancora_valor` no lugar de "unidade normalizada + rótulo" (o rótulo, como "T2 E05", é montado na leitura), `criada_em` e `editada_em`. Índice único parcial garante uma anotação `final` por ciclo; tirar a obra da biblioteca apaga as anotações. `modo_spoiler` entrou em `preferencias`, com `auto_concluidas` como padrão.

**meta** ★: usuario_id, ano, acervo (um dos tipos de obra), alvo (ciclos concluídos). *Única por (usuario_id, ano, acervo).*
*Implementado na 1.11 (tabela `metas`):* chave primária (usuario_id, ano, acervo), `alvo` entre 1 e 1000 (check), `atualizada_em`.

## Listas

**lista**: id, usuario_id, nome, descricao, capa, visibilidade (`privada | link | publica`), token_link★, created_at.
**lista_item**: lista_id, obra_id, posicao, nota_curadoria.
**lista_salva** ★: lista_id, usuario_id, salva_em.
*Removido:* ~~ordem_manual~~ (a posição já define a ordem).

## Pessoas e conta

**perfil**: usuario_id, username, nome_exibicao, avatar, bio, fuso_horario, publico, flags_visibilidade, participa_ranking, papel★ (`usuario | moderador | admin`), obras_destaque★ (até 4), regras_aceitas_em★, termos_aceitos_em★, declarou_maioridade_16_em★, onboarding_concluido_em★ (nula = ainda não passou pelas boas-vindas).

**preferencias** ★: usuario_id, tema, modo_spoiler (`auto_concluidas | sempre_ocultar | nunca_ocultar`), idioma, notificacoes (por tipo × canal).

**bloqueio**: usuario_id, bloqueado_id.

**exportacao** ★: id, usuario_id, pedida_em, pronta_em, expira_em, arquivo (ZIP), tamanho. Um pedido de exportação de dados (LGPD); expira em 7 dias e um job diário apaga os vencidos.

## Comunidade

**forum** (categoria): id, slug, nome, descricao, icone, ordem.
**topico**: id, forum_id, autor_id, obra_id (nullable), titulo, corpo, contem_spoiler (obrigatório se houver obra), ancora_spoiler★ (nullable), fixado, trancado, contagem_respostas, ultima_atividade_em, created_at, editado_em, deletado_em.
**resposta**: id, topico_id, autor_id, resposta_pai_id, corpo, contem_spoiler, created_at, editado_em, deletado_em.
**reacao**: id, alvo_tipo (`topico | resposta | anotacao | lista`), alvo_id, usuario_id, tipo.
**mencao** ★: origem (tipo, id), usuario_mencionado_id.
**notificacao** ★: id, usuario_id, tipo, referencia (tipo, id), lida_em, created_at.

## Moderação

**denuncia**: id, alvo_tipo (+ `perfil | obra`★), alvo_id, denunciante_id, motivo, status, moderador_id★, resolvida_em★, created_at.
**acao_moderacao** ★: id, moderador_id, alvo, acao (`remover | trancar | fixar | suspender | validar_obra | mesclar_obra…`), motivo, created_at.
**suspensao** ★: usuario_id, inicio, fim, motivo.
**reporte_obra** ★: obra_id, usuario_id, campo, sugestao, status.

## Gamificação

**coroa**: id, slug, nome, descricao, icone, categoria, regra (estruturada), raridade.
**usuario_coroa**: usuario_id, coroa_id, desbloqueada_em, progresso_atual.
**evento_xp** ★ (se houver XP, [D18]): usuario_id, origem, pontos, em. *Um livro-razão auditável; o total é derivado dele.*
**ranking_snapshot**: id, tipo, periodo, escopo_id, usuario_id, valor, posicao, calculado_em.

## Relacionamentos principais
```
usuario 1─N registro N─1 obra
registro 1─N ciclo 1─N historico_progresso
ciclo 1─N anotacao
obra N─N pessoa (com papel) · obra N─N genero · obra N─N obra (relação)
obra 1─N temporada (série) · obra N─1 franquia
usuario 1─N lista 1─N lista_item N─1 obra
forum 1─N topico 1─N resposta ; topico N─1 obra (opcional)
```

## Extensões futuras (não implementar no lançamento)
- **Acervo Frisos (HQ/mangá):** novo valor `hq` em `obra.tipo`, mais `formato_hq` (`edicao_unica | serie`), `ultimo_capitulo_conhecido` e a entidade **volume** (obra_id, numero, titulo, capitulo_inicial, capitulo_final, total_paginas, data_lancamento). Novos modos de progresso: `capitulos` e `volumes`. Ver [04 · Apêndice A](04-dominio-e-regras.md#apêndice-a--acervo-futuro-frisos-hqmangá).

## Requisitos de acesso (sem tecnologia)
*Aplicados na API por políticas de autorização e cobertos por testes de integração ([10 §3.3](10-stack-e-arquitetura.md#33-autenticação-e-autorização)).*

- Cada usuário só lê e escreve os próprios registros, ciclos, anotações privadas, listas privadas e preferências.
- Conteúdo público (perfis opt-in, listas públicas, anotações públicas, fórum) pode ser lido por usuários autenticados (e por visitantes? [D19]).
- O bloqueio filtra o conteúdo nos dois sentidos.
- Agregados anônimos nunca expõem registros individuais ([D8]).
