# 04 · Domínio e regras de negócio

## Glossário
| Termo | Significado |
|---|---|
| **Obra** | Livro, filme ou série no catálogo compartilhado |
| **Acervo** | Agrupamento por tipo: Rolos de Pergaminho (livros), Anfiteatro (filmes), Crônicas (séries). Futuro: Frisos (HQ/mangá, Apêndice A). |
| **Registro** | Relação de *um usuário* com *uma obra* (status atual, favorito, nota) |
| **Ciclo** | Uma leitura ou assistida específica dentro de um registro (início, fim, progresso, onde consumiu). Reler cria um novo ciclo. |
| **Anotação** | Comentário pessoal, "durante" (ancorado) ou "final" (resenha) |
| **Coroa** | Conquista |

## 1. Registro, status e ciclos

### 1.1 Status
Uma única nomenclatura, usada em toda a documentação (corrige E1):

| Código | Rótulo (UI, plural na aba) | Descrição |
|---|---|---|
| `desejado` | Desejado / Desejados | Quero consumir |
| `em_curso` | Em curso | Consumindo agora |
| `em_pausa` | Em pausa | Parei, mas pretendo voltar (✅ D4) |
| `concluido` | Concluído / Concluídos | Terminei |
| `abandonado` | Abandonado / Abandonados | Desisti (motivo opcional) |

**Séries em andamento (✅ D4):** quando o usuário assiste a tudo o que já foi lançado de uma série que não terminou, o registro fica `concluido` com a marca **"em dia"**. Não existe status novo. Quando sai uma nova temporada, o registro aparece em "Continue de onde parou" com o aviso "novidade disponível" e uma ação que o reabre como `em_curso` **no mesmo ciclo**. Para estatísticas, conta a data em que o usuário ficou em dia pela última vez. Quando a obra é finalizada, a marca "em dia" some e o registro vira uma conclusão definitiva.

### 1.2 Ciclos (releituras e reassistidas)
- Um registro tem **N ciclos**. O status do registro reflete o ciclo mais recente.
- Estatísticas, Pergaminho do Tempo e rankings contam **ciclos concluídos**, cada um no seu período.
- Reler ou reassistir: "Ler de novo" em uma obra concluída abre um novo ciclo `em_curso`.
- A nota fica no registro (opinião atual). Opcional: nota por ciclo [D6].

### 1.3 Transições
```
           ┌────────────── (registrar consumo passado) ──────────────┐
           │                                                          ▼
 (nenhum) → desejado → em_curso ⇄ em_pausa         →           concluido
                │          │           │                            │
                └──────────┴───────────┴──→ abandonado ──(retomar)──┘
 concluido → "ler/assistir de novo" → novo ciclo em_curso
 abandonado → "retomar" → em_curso (mesmo ciclo)  ← conta para a Coroa do Retorno
```
- **Qualquer estado → Concluído direto** é permitido, com data de término aproximada (dia, mês ou só o ano). Esse é o fluxo principal na importação e no onboarding (corrige E7).
- Toda transição gera um **evento de status** com data (L15).
- Ao abandonar: motivo opcional ("por que parei") e o progresso guardado é preservado.

### 1.4 Ritual de encerramento
Ao marcar como Concluído, abre-se uma sequência que pode ser pulada:
1. Nota em estrelas
2. Resenha final (com escolha de spoiler)
3. Confirmação da data de término
4. **Onde consumiu** (tags de streaming/formato, ★ novo)
5. Se a conclusão desbloquear uma Coroa → animação do louro

*Implementado na 1.8:*
- **Quando abre:** logo depois de concluir, de qualquer lugar: "Concluir…", "Concluir hoje", "Assisti", "Já li" e o progresso rápido da biblioteca, onde o próprio diálogo vira o ritual. Em concluído, "Encerramento…" reabre o ritual para revisar.
- **Passos:**
  1. Nota e lucerna.
  2. Resenha: é a anotação final do ciclo (1.7). O passo sai se o ciclo já tem uma.
  3. Data de término: só aparece se a conclusão usou "hoje" sem perguntar. Corrigir a data não pode ir antes do início nem do fim do ciclo anterior.
  4. Onde consumiu.
  5. Um resumo.
- **Pular:** cada passo tem "Pular", e fechar o diálogo pula o resto. A conclusão já está gravada antes do ritual começar.
- **Onde consumiu:**
  - Até 5 tags por ciclo, com até 30 caracteres cada.
  - As tags padrão de cada acervo ficam no código. Livro: físico, e-book, audiolivro, biblioteca, emprestado. Filme e série: streamings, TV aberta, Blu-ray ou DVD, e cinema só para filme.
  - As tags da pessoa são as que ela já usou naquele acervo, das mais usadas para as menos.
  - Nomes iguais depois de normalizados (caixa, acento, pontuação) são a mesma tag, e fica a grafia que já existia.

## 2. Progresso por acervo

| Acervo | Unidade | Detalhes |
|---|---|---|
| Livro | página / total | O total é **editável por ciclo** (edições diferem, L13). Modo alternativo: **%** (e-book) ou **minutos** (audiolivro). Para "páginas lidas", % é convertido usando o total de páginas da obra. |
| Série (Crônicas) | temporada + episódio ("T2 E07") | Botão **+1 episódio** que avança para a próxima temporada ao terminar a atual. Marcar a temporada inteira com um toque. Ao chegar ao último episódio disponível, oferecer a conclusão. |
| Filme | opcional: minuto (hh:mm) | O caminho principal é **"Assisti"** com um toque (M6). O progresso por minuto fica para quem parou no meio. |
- Toda atualização gera uma **entrada de histórico** (valor e delta numa unidade normalizada: páginas, índice do episódio ou minutos), que alimenta o gráfico de ritmo, a Coroa da Constância e o heatmap.
- Atualizar o progresso de um item `desejado` move ele automaticamente para `em_curso`.
- *Implementado na 1.5:* o progresso é sempre a **posição absoluta** (página, %, minuto ou índice do episódio), nunca um incremento; o delta é calculado no servidor. Atualizar algo `em_pausa` ou `abandonado` também o retoma. O mesmo valor no mesmo modo não gera entrada no histórico. O delta fica nulo quando a unidade muda sem conversão possível (por exemplo, páginas para minutos, ou % sem total de páginas). Sem total conhecido, o teto é 100.000.
- **Em dia (séries):** concluir uma série `em_andamento` ou em `hiato` no modo episódios marca o ciclo como em dia desde a data de conclusão. Se sair episódio novo, a página oferece o próximo; marcá-lo reabre **o mesmo ciclo** (volta a `em_curso`), e chegar de novo ao fim oferece "Ficar em dia". Série finalizada e concluída não fica "em dia", só concluída.
- Uma obra concluída não recebe progresso, exceto a série em dia com episódio novo. Reler ou reassistir começa um ciclo novo, que herda o modo e o total de páginas da edição.

## 3. Bloqueador de spoiler

### Onde vale
Anotações pessoais visíveis a outros, resenhas públicas, tópicos, respostas e descrições de lista.

### Como funciona
- Conteúdo marcado como spoiler aparece **coberto** (`spoiler-cover`) com o ícone de lacre e o texto "Selado: contém spoiler. Toque para abrir".
- A revelação é individual e não persiste entre sessões.
- **Configuração global (uma única, com 3 valores, corrige E9):**
  - *Revelar automaticamente em obras que concluí* (padrão)
  - *Sempre ocultar*
  - *Nunca ocultar*
- **Proteção contextual por progresso** (diferencial): se o conteúdo está ancorado num ponto à frente do progresso do usuário (página 300 contra página 100; T3E01 contra T2E05), ele fica oculto mesmo sem a marca de spoiler, com o aviso "De um ponto à frente do seu progresso". A comparação de séries usa o índice absoluto do episódio. A regra é genérica (posição normalizada na unidade do acervo), para valer também em acervos futuros.
- **Fórum (corrige E8):** em tópicos vinculados a uma obra, *declarar* se há spoiler é obrigatório (sim/não). Quando a resposta é "sim", o título também fica oculto: "[Selado] Tópico em *Obra*". Âncora opcional: "spoilers até T2E05" (M7).
- **Spoiler cruzado de adaptação (M7):** marcação opcional "contém spoiler do livro" em discussões de filme ou série.

### Anotações
1. **Durante:** ancoradas no ponto exato e exibidas como linha do tempo na página da obra.
2. **Final:** uma por ciclo, em destaque junto da nota.

Editor com markdown básico (negrito, itálico, citação) e contador de caracteres. Limites [D13]: resenha 5.000, anotação 1.000, bio 160.

Visibilidade da anotação: privada (padrão) ou pública. Publicar uma anotação torna visível que o usuário tem aquela obra registrada, e a UI avisa isso.

*Implementado na 1.7:*
- **Âncora:** uma anotação "durante" sem âncora fica no ponto atual do ciclo, e a pessoa pode mudar o ponto. A âncora guarda o modo e o valor da época (página, %, minuto ou índice do episódio). A anotação final não tem âncora, só pode ser escrita depois de concluir e é a resenha do ciclo, com limite de 5.000 caracteres.
- **Selo:** calculado pela API para quem lê.
  - `nunca_ocultar` não sela nada.
  - Em `auto_concluidas`, nada fica selado enquanto o status é concluído.
  - Nos demais casos, sela o que está marcado como spoiler e o que está à frente do ponto atual do ciclo atual.
- **Comparação de pontos:** páginas e % se comparam pelo total de páginas. Unidades sem conversão (páginas contra minutos) não selam.
- **Releitura:** é o caso principal da proteção contextual. As anotações da leitura anterior que estão à frente ficam seladas, e a final anterior conta como "no fim".
- **Edição:** só aparece como "editado". A visibilidade é sempre privada na fase 1.

## 4. Listas
- Nomeadas e livres, podem misturar acervos ("Clássicos russos", "Maratona de outubro").
- Capa, descrição, reordenação por arrastar, nota de curadoria por item, contador "concluí X de Y".
- Visibilidade: **privada** · **link secreto** (token revogável) · **pública** (aparece no catálogo e na busca).
- Listas públicas recebem reações e podem ser **salvas** por outros usuários (L19). A lista salva acompanha a original; "duplicar" cria uma cópia editável.

## 5. Avaliação: O Clarim da Fama
- Estrelas de 0,5 a 5 (passos de 0,5). A nota é **opcional** (pode não existir).
- Nota 5 = selo **"Aclamado pelo Clarim de Clio"**. **Corrige E10:** o selo é **pessoal**, aparece no meu registro, no meu perfil público e nas minhas resenhas, nunca como selo da obra no catálogo. A reação do fórum "aclamar" passa a se chamar **"apreciar"** (✅ D7).
- Nota da comunidade: média agregada e anônima dos registros com nota [D8]. Só aparece com 5 avaliações ou mais.

*Implementado na 1.8:* a nota vale depois de começar (não em "desejado") e pode ser tirada. O selo Aclamado é a nota 5 no momento, e some se a nota mudar. Favoritar com a lucerna vale em qualquer status. Na biblioteca, os filtros são nota mínima ("5 estrelas" lista as aclamadas), onde consumiu (em qualquer ciclo) e favoritas, e há a ordem "Maior nota".

## 6. Cadastro de obras
1. **Busca em catálogo externo** preenche os metadados (filmes/séries e livros) [D12]. Os IDs externos (ISBN, IDs de catálogo) são guardados. *Implementado na 1.10:* escolher um resultado grava a obra já **validada** (os dados vêm de uma fonte reconhecida), com o ID externo e a capa de origem. Se alguém já a trouxe, é a mesma obra. Se a fonte não tiver dados mínimos (ex.: série sem temporadas), o caminho é o cadastro manual.
2. **Cadastro manual completo** é o caminho obrigatório quando a obra não existe ou a integração está fora do ar. Inclui upload de capa (entrega 1.9). Anos antes de Cristo são aceitos (negativos; não existe ano zero).
3. **Duplicatas:** verificar por ID externo, por título original + ano e por título traduzido + ano antes de criar.
   - **ID externo igual** (ex.: o mesmo ISBN) é a mesma obra: o cadastro é **bloqueado**. Se a obra existente for pendente de outra pessoa, o aviso não revela qual é.
   - **Título parecido** é só um alerta: mesmo acervo, título traduzido ou original igual depois de normalizado (sem acento, caixa e pontuação) e ano a até 1 de distância (ou sem ano). Quem cadastra vê as candidatas e pode confirmar que é outra obra.
   - Só entram como candidatas as obras que a pessoa pode ver (validadas ou criadas por ela).
4. **Obras criadas por usuário [D14]:** ficam como `pendente`, visíveis só para quem criou (e para quem tiver o link?) até a validação por moderação ou um critério automático (ex.: 3 usuários independentes). Pendentes não pontuam em ranking público.
5. "Reportar dado incorreto" na página da obra alimenta a fila de moderação.

## 7. Meta anual (✅ D15)
- **Uma meta por acervo**, cada uma opcional (ex.: "24 livros, 50 filmes, 10 séries").
- A meta é medida em **ciclos concluídos** no ano civil, no fuso do usuário. Releituras contam. Séries "em dia" contam uma vez por ano em que o usuário ficou em dia.
- A Clepsidra mostra **um recipiente por acervo** com meta definida, e o principal é o do acervo com mais progresso relativo. Acervos sem meta não aparecem.
- A meta pode ser editada durante o ano, e o histórico guarda a última versão de cada ano.

*Implementado na 1.11:* metas valem para o ano corrente e o seguinte (para planejar na virada); anos passados ficam travados. Alvo de 1 a 1000. A Clepsidra mínima fica no Perfil: recipientes só dos acervos com meta (o principal, maior, é o de maior progresso relativo), o total do ano de todos os acervos e o editor de metas. Um ciclo conta na data de término; numa série reaberta por novidade, na última vez que ficou em dia.

## 8. Privacidade
- Tudo é **privado por padrão**: registros, anotações, listas.
- O perfil público é **opt-in**, com um toggle por seção: acervo, notas, listas, coroas, estatísticas.
- Os rankings são **opt-in explícito**. Sair a qualquer momento não remove as Coroas.
- Agregados anônimos (nota da comunidade, "em alta"): ver [D8]. Precisa estar na política de privacidade.
- **Excluir conta:** apaga os dados pessoais. Posts do fórum ficam como "[usuário removido]" ou são apagados [D16].
- **Exportar dados:** CSV e JSON com tudo do usuário (registros, ciclos, anotações, listas).
- *Como ficou na fase 1 (entrega 1.12):*
  - **Exportar:** um job monta um ZIP com `clio.json` (conta, perfil, preferências, registros com ciclos, eventos, progresso e anotações, metas e obras cadastradas) e as planilhas `registros.csv`, `ciclos.csv`, `anotacoes.csv` e `metas.csv` (UTF-8 com BOM, RFC 4180). O arquivo fica no banco (não no armazenamento de imagens, que é de leitura pública), vale 7 dias, só baixa com a mesma conta conectada e chega um aviso por e-mail. Um pedido ainda em preparo é reaproveitado.
  - **Excluir:** com senha, a senha confirma e a exclusão começa na hora. Sem senha (link ou Google), uma sessão aberta não basta: vai um link de confirmação ao e-mail da conta (vale 3 horas; abrir de novo não muda nada), e a exclusão só começa no clique. Ao começar, a conta é bloqueada (nenhum login entra, nem redefinindo a senha) e todas as sessões são encerradas; logo em seguida um job apaga a biblioteca (com ciclos, eventos, progresso e anotações), as obras pendentes que só a pessoa cadastrou (com as capas), o avatar e os envios, e por fim o usuário (perfil, preferências, metas, sessões, exportações e logins vão em cascata). Obras já validadas ficam no catálogo, sem autoria. Um e-mail de despedida confirma. **Sem carência por enquanto:** a exclusão é imediata.

## 9. Notificações (L20)
Tipos: resposta a tópico meu, menção, reação, lista salva, coroa desbloqueada, nova temporada de série que acompanho, decisão de moderação.
Canais: no app (sempre), push e e-mail (opt-in por tipo). Resumo semanal opcional.

## 10. Extensibilidade de acervos
Para que um novo acervo (como Frisos) entre sem retrabalho, o lançamento já segue estas regras:
- O **tipo de obra é uma lista aberta**, nunca um booleano nem uma suposição fixa de "3 tipos" no código ou na UI.
- Cada acervo declara num só lugar: nome temático, nome funcional, ícone, unidades de progresso, como normaliza a posição (para spoiler contextual e histórico) e quais métricas alimenta (páginas, horas ou nenhuma).
- O seletor de acervo, os filtros, a Clepsidra, as metas e os trilhos do Catálogo são gerados a partir dessa lista.
- Os modos de progresso (`paginas`, `percentual`, `minutos`, `episodios`) são uma lista aberta.
- A marca "em dia" vale para qualquer obra com situação de publicação "em andamento", não só para séries.

---

## Apêndice A · Acervo futuro: Frisos (HQ/mangá)
> **Fora do lançamento** (D2, revisado em 2026-12-20). Fica registrado aqui para uso futuro. O nome e o ícone estão reservados.

- **Nome:** Frisos. Os frisos narrativos (Partenon, Coluna de Trajano) eram as histórias em imagens sequenciais da antiguidade.
- **Abrange:** HQ, graphic novel, mangá e webtoon.
- **Progresso:** na **edição única**, página / total. Na **série**, volume + capítulo ("Vol. 3 · Cap. 24"), com botão "+1 capítulo" e "marcar volume inteiro". O usuário escolhe no ciclo se lê por capítulo (scan/webtoon) ou por volume (encadernado).
- **Spoiler contextual:** pelo índice absoluto do capítulo.
- **Em dia:** vale para mangás em publicação. Um novo capítulo ou volume reabre o registro.
- **Dados necessários:** formato (edição única ou série), entidade de volume (número, capítulos inicial e final, páginas, lançamento), último capítulo conhecido, situação de publicação (incluindo "hiato") e a relação de adaptação mangá ↔ anime.
- **Fontes de metadados (a validar):** o Google Books e o Open Library servem só para a *edição* (ISBN, volume brasileiro, páginas). Série, capítulos, situação e relação com anime vêm de AniList ou MyAnimeList. Para HQ ocidental: Grand Comics Database, Comic Vine e Metron. Conferir os termos de uso e o uso comercial de cada fonte.
- **Importação:** MyAnimeList e AniList (listas de mangá).
- **Coroas:** a definir (ex.: "Coroa do Friso", por ler um mangá completo com 20 volumes ou mais).
- **Fórum:** categoria Frisos.
