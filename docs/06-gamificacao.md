# 06 · Perfil, Clepsidra e gamificação

## 1. Clepsidra (estatísticas)
A metáfora é a do relógio de água. Elemento principal: recipientes verticais, um por acervo com meta, que se enchem de dourado conforme a meta anual, com a coroa de louros no topo (ver [04 §7](04-dominio-e-regras.md#7-meta-anual--d15)). **A metáfora é decorativa**; os dados ficam em gráficos convencionais e legíveis.

**Período:** ano corrente · mês corrente · ano específico · todo o histórico.

- Total concluído no período, por acervo (cards e rosca)
- Evolução mensal em barras empilhadas por acervo
- **Páginas lidas** e **horas assistidas** (filmes mais episódios × duração média do episódio, L9)
- Nota média geral e por acervo, com histograma de estrelas
- Top gêneros · top autores · top diretores e criadores (depende de pessoas com papel, L10)
- **Onde consumiu:** distribuição por serviço ou formato (Netflix, Prime Video, Max, Disney+, Globoplay, Apple TV+, Mubi, cinema, físico, e-book, audiolivro, outro), com tags novas criadas pelo usuário
- Taxa de abandono e tempo médio para concluir
- Releituras e reassistidas
- Heatmap de atividade estilo calendário (token `heatmap`, nos dois temas)
- **Retrospectiva "Seu ano em Clio"**, exportável como imagem

## 2. Coroas (conquistas)
Derivadas das métricas reais: sem moeda, sem loja. Todo badge é uma coroa de louros, e a raridade aparece no acabamento: bronze → prata → ouro. O progresso parcial fica visível.

As regras precisam ser **computáveis** (corrige M4):

| Coroa | Condição (proposta computável) | Observação |
|---|---|---|
| Coroa da Verdade | 5 livros do gênero "Não-ficção" concluídos | precisa da taxonomia de gêneros |
| Coroa do Tempo | ~~Maratonar uma série histórica~~ → 3 obras do gênero "Histórico" concluídas no mesmo mês | redefinida |
| Coroa do Maratonista | 5 ciclos concluídos em 7 dias corridos | |
| Coroa da Constância | 30 dias seguidos com progresso registrado (no fuso do usuário) | |
| Coroa do Crítico | 50 resenhas finais com 200 caracteres ou mais | o mínimo evita spam |
| Coroa do Explorador | Concluídos em 10 gêneros diferentes | |
| Coroa do Fôlego | Livro com mais de 800 páginas concluído | |
| Coroa da Vigília | Série completa (finalizada) concluída em menos de 7 dias desde o início do ciclo | |
| Coroa do Retorno | Retomar e concluir uma obra antes abandonada | |
| Coroa do Curador | Uma lista pública salva por 10 usuários distintos | |

Variações bronze, prata e ouro (ex.: Crítico 10/50/200) [D18].

## 3. Rankings (todos opt-in) — escopo reduzido (M1)
**Lançamento (fase 4):**
- **Contagem:** livros, filmes e episódios concluídos no mês e no ano.
- **Volume:** páginas e horas no mês e no ano.

Separar contagem de volume resolve a contradição E11: os rankings de contagem são unitários, os de volume usam páginas ou minutos.

**Depois (avaliar com dados reais):** maior leitor de um autor ou espectador de um diretor, por gênero, por serviço, ligas mensais em grupos, desafios sazonais com coroa exclusiva.

### Regras anti-abuso (desde o primeiro ranking)
- Só conta ciclo com data de término preenchida, de obra **validada** do catálogo.
- Limite diário de conclusões que pontuam (ex.: 3 livros, 5 filmes, 30 episódios). O excedente entra no acervo mas não pontua.
- **Importações não pontuam em ranking** (só em Coroas pessoais).
- Ciclos com data retroativa a mais de 7 dias não pontuam em ranking.
- Recalculado por rotina diária, nunca em tempo real.
- Sair do ranking a qualquer momento sem perder Coroas.

## 4. XP e níveis [D18]
Proposta mais simples que a original (M2):
- XP por ciclo concluído, ponderado pelo volume (páginas ou minutos), com teto diário.
- XP por resenha final (com 200 caracteres ou mais).
- XP por reação **recebida** no fórum, com teto diário. Não há XP por postar.
- **Níveis:** Aprendiz · Escriba · Cronista · *Erudito* (antes "Analista", M3) · Historiador · Musa.
- Alternativa: **descartar o XP** e deixar só as Coroas. Combina mais com o tom contemplativo.

## 5. Edição de perfil
Foto (com recorte), nome de exibição, username, bio, até 4 obras em destaque escolhidas entre as favoritas (M10), toggles de visibilidade por seção, participação em ranking e prévia do perfil público.
