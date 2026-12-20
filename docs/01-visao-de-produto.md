# 01 · Visão de produto

> Itens marcados com **[D#]** dependem de uma decisão em [09-decisoes-pendentes.md](09-decisoes-pendentes.md).

## O que é
**Clio** é um registro pessoal de consumo cultural (livros, filmes e séries) num só lugar, com estética de antiguidade clássica. O nome vem de Clio, a musa grega da história, representada com pergaminho, livro, clarim e coroa de louros.

O usuário:
1. **registra** o que quer consumir, o que está consumindo, o que concluiu e o que abandonou;
2. **acompanha o progresso** de forma específica para cada mídia (página, episódio, minuto);
3. **anota** durante e ao final, com proteção de spoiler;
4. **avalia** e **monta listas**;
5. **descobre** obras num catálogo geral;
6. **conversa** com outros usuários num fórum;
7. **vê suas métricas** e conquistas (gamificação derivada de dados reais).

## Problema
Quem lê e assiste usa hoje dois ou três apps (Skoob ou Goodreads para livros, Letterboxd para filmes, TV Time, Trakt ou Serializd para séries). Os dados ficam espalhados, não existe uma visão única do "meu ano cultural" e nenhum desses apps protege bem contra spoiler conforme o seu progresso.

## Público-alvo [D1]
Hipótese inicial: brasileiros de 20 a 40 anos que consomem os três formatos com regularidade e gostam de registrar e refletir (perfil "diário de leitura" mais do que "rede social").

## Diferenciais
1. **Três mídias, um registro**: estatísticas e retrospectiva unificadas.
2. **Spoiler contextual por progresso**: o app sabe onde você está e esconde o que vem depois.
3. **Anotações ancoradas** no ponto exato (página, episódio, minuto).
4. **Identidade forte e contemplativa**, longe da estética genérica de rede social.
5. **Privado por padrão.** O social é opt-in.

## Princípios
- **Registro antes de rede social.** O app precisa ser excelente para um único usuário, sem comunidade nenhuma.
- **O tema nunca atrapalha a função.** Todo nome temático tem um descritor funcional.
- **Privacidade conservadora.** Nada fica público sem ação explícita.
- **Gamificação honesta.** Ela é derivada do que a pessoa realmente fez: sem moeda, sem loja, sem dark patterns.
- **Registrar tem que ser rápido.** Atualizar o progresso leva no máximo 2 toques a partir de qualquer tela.

## Escopo de mídia ✅ D2
No lançamento entram **três acervos**: livro, filme e série. O modelo de tipos é **extensível**, para que um novo acervo entre sem retrabalho. Mapeamento:
- Audiolivro e e-book → livro (com progresso em % ou em minutos)
- Minissérie, anime e novela → série
- Documentário → filme ou série, conforme o formato
- HQ, graphic novel, mangá e webtoon → **fora do lançamento**. Candidato a 4º acervo (**Frisos**), já especificado em [04 · Apêndice A](04-dominio-e-regras.md#apêndice-a--acervo-futuro-frisos-hqmangá).

## Métricas de sucesso [D1]
- Ativação: % de novos usuários com 5 ou mais registros na primeira semana (importação conta).
- Retenção: usuários que atualizam o progresso em 2 semanas ou mais de cada mês.
- Profundidade: % de conclusões com nota ou resenha.

## Modelo de negócio [D1]
Indefinido. Opções: gratuito com doação, freemium (retrospectiva avançada, temas e estatísticas extras como premium) ou totalmente gratuito. A decisão afeta o roadmap (o que reservar) e o custo de infraestrutura.

## Restrições legais
- LGPD: política de privacidade, base legal, exportação e exclusão de dados, encarregado (DPO) se aplicável.
- Termos de uso e regras da comunidade. **Idade mínima: 16 anos** (✅ D10), declarada no cadastro.
- Verificação de marca "Clio" no INPI antes do lançamento público. [D11]
