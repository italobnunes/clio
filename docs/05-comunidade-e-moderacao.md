# 05 · Fórum Romano (comunidade) e moderação

## 1. Estrutura
Categorias → tópicos → respostas (um nível de aninhamento). Os cabeçalhos de categoria usam Cinzel sobre uma faixa de mármore com filete dourado.

**Categorias iniciais:** Rolos de Pergaminho · Anfiteatro · Crônicas · Recomendações · Clubes de leitura · Adaptações · Ágora (assuntos livres).

**Fórum por obra:** toda obra tem a aba "Discussões" na sua página, com os tópicos vinculados e criação direta dali. É a mesma entidade de tópico (com obra vinculada), não uma tela duplicada.

## 2. Funcionalidades
- Criar, editar e excluir os próprios tópicos e respostas. A exclusão é lógica, e um conteúdo excluído com respostas aparece como "[removido]".
- Edição: marca "editado" com data [D13: histórico visível?].
- Ordenação: recentes · mais ativos · mais apreciados.
- Citar trecho ao responder. Menções com `@username`.
- **Reações leves** sem voto negativo. *apreciar* · *concordo* · *marcante* (✅ D7, para não colidir com o selo "Aclamado").
- **Feed** (dentro do Fórum): tópicos ativos, discussões de obras do meu acervo, resenhas públicas e listas em destaque.
- Notificações de resposta e menção, com controle granular (ver [04 §9](04-dominio-e-regras.md#9-notificações-l20)).

## 3. Grafo social [D17]
O original não tem "seguir". Opções:
- **A.** Sem seguir: o feed é por obras e temas (mais simples, combina com "registro antes de rede social").
- **B.** Seguir unidirecional: o feed inclui as atividades públicas de quem eu sigo.

Recomendação: **A no lançamento**, com B avaliado depois.

## 4. Segurança e moderação (requisito, não extra)
- **Denunciar** qualquer conteúdo de usuário: tópico, resposta, resenha, lista, perfil e obra cadastrada.
- **Bloquear** usuário: oculta o conteúdo nos dois sentidos e impede menções e respostas diretas.
- **Papéis:** `usuario` · `moderador` · `admin` (L21). O admin nomeia moderadores.
- **Painel de moderação:** fila de denúncias, fila de obras pendentes e reportes de dados, trancar ou fixar tópico, remover conteúdo (com motivo), suspender usuário com prazo, histórico de ações (auditoria).
- **Recurso:** o usuário suspenso ou com conteúdo removido recebe o motivo e pode contestar uma vez.
- Limite de frequência para criar tópicos, respostas e denúncias. Contas novas têm limites menores.
- Filtro básico de links e spam: contas novas não postam links nas primeiras 24h ou nos primeiros N posts.
- **Regras da comunidade** com aceite no primeiro post (a data do aceite fica registrada).
- **Username:** pode ser trocado uma vez a cada 30 dias. O antigo fica reservado por 30 dias, e menções antigas apontam para o ID, não para o texto [D13].
