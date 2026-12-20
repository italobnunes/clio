# 02 · Identidade visual

**Estética:** *antiguidade clássica noturna*: céu profundo, ouro de inscrição, papiro. Elegante, contemplativa, monumental. **Proibido:** neon, gradientes vibrantes, glassmorphism.

O **modo escuro** é o padrão e a expressão principal da marca. O **modo claro** (papiro) é a alternativa de leitura confortável.

## 1. Paleta (tokens primitivos)

Valores mantidos do documento original, com três adições marcadas com ★.

```css
/* Azul real profundo */
--midnight-900: #0D1330;  --midnight-800: #141C42;
--midnight-700: #1E2856;  --midnight-500: #2E3C72;

/* Dourado envelhecido */
--gold-700: #9A7B1C;  --gold-500: #C9A227;  --gold-300: #E0C068;
--gold-ink: #7A6010;  /* ★ dourado legível como texto sobre papiro/marfim (5,04:1) */

/* Marfim e papiro */
--ivory: #FBF8F0;  --papyrus: #F2EBDA;  --papyrus-edge: #E4D9C0;

/* Mármore */
--marble-100: #EDECE8;  --marble-300: #D8D6D0;  --marble-500: #B0AEA7;

/* Tinta */
--ink-900: #161D3C;  --ink-600: #46507A;
--parchment-txt: #EFE9DA;  --parchment-dim: #A9B0CA;
```

### 1.2 Estados
O original só definia "concluído" e "abandonado", e as duas cores reprovavam no escuro. Proposta:

| Status | Claro (sobre papiro) | Escuro (sobre midnight-900) |
|---|---|---|
| Desejado | `--ink-600` #46507A (6,57) | `--parchment-dim` #A9B0CA (8,46) |
| Em curso | `--gold-ink` #7A6010 (5,04) | `--gold-500` #C9A227 (7,53) |
| Concluído | `--verdigris` #4F7A6B (4,08 — só ícone/borda) / texto: #3F6457 (5,57) | ★ `--verdigris-light` #6E9A8A (5,77) |
| Abandonado | `--terracotta` #9C4B3A (5,08) | ★ `--terracotta-light` #C46A55 (4,81) |
| Em pausa / aguardando temporada | `--marble-500` só ícone + rótulo em `--ink-600` | `--marble-500` |

> O status nunca é comunicado só por cor: sempre há ícone ou rótulo junto.

## 2. Tokens semânticos (por tema)

Os componentes usam **apenas** tokens semânticos, nunca primitivos. O original usava primitivos de tema escuro em contextos que também aparecem no claro.

| Token semântico | Claro | Escuro |
|---|---|---|
| `bg` | papyrus | midnight-900 |
| `surface` | ivory | midnight-800 |
| `surface-raised` / hover | marble-100 | midnight-700 |
| `border` / divisor | papyrus-edge (1px) | midnight-500 (1px) |
| `text` | ink-900 | parchment-txt |
| `text-secondary` / **subtítulo funcional** | **ink-600** | parchment-dim |
| `text-tertiary` (só ≥ 18px ou ícones) | ink-600 com 80% | marble-500 |
| `accent` (CTA, estrelas, conquistas) | gold-500 em preenchimento / gold-ink em texto | gold-500 |
| `accent-hover` | gold-700 | gold-300 |
| `spoiler-cover` | papyrus-edge + ícone ink-600 | midnight-700 + ícone parchment-dim |
| `timeline-band` (Pergaminho do Tempo) | ivory com filete gold-500 | midnight-800 com filete gold-500 |
| `heatmap` 0 → máx | papyrus-edge → gold-ink | midnight-700 → gold-500 |

### 2.2 Contraste verificado (WCAG 2.x)

| Par | Razão | Resultado |
|---|---|---|
| ink-900 / papyrus | 13,86 | ✅ |
| ink-600 / papyrus | 6,57 | ✅ |
| parchment-txt / midnight-900 | 15,04 | ✅ |
| parchment-dim / midnight-900 | 8,46 | ✅ |
| gold-500 / midnight-900 | 7,53 | ✅ |
| gold-ink / papyrus | 5,04 | ✅ |
| ~~marble-500 / papyrus~~ (subtítulo no original) | 1,87 | ❌ corrigido |
| ~~gold-700 / papyrus~~ (texto no original) | 3,38 | ❌ só para texto ≥ 24px ou ícone |
| ~~gold-500 / papyrus~~ | 2,04 | ❌ só preenchimento com texto escuro por cima |

### 2.3 Regras de uso
- **O dourado é escasso e cerimonial:** ação principal, estrelas, conquistas e wordmark. Nunca em fundo de área grande nem em texto corrido.
- Divisores com **1px** (0,5px some em telas 1x).
- Texturas de mármore ou papiro só no fundo, com opacidade ≤ 4%.

## 3. Tipografia

| Uso | Fonte | Observação |
|---|---|---|
| Wordmark e títulos curtos de seção | **Cinzel** 500 | `letter-spacing: 0.12em`, só caixa alta. Números grandes de métricas também. |
| Nomes de obras, citações, resenhas | **Cormorant Garamond** | Clima literário. Mínimo 18px para texto corrido (a altura-x é pequena). |
| Interface, rótulos, números, texto corrido | **Inter** | Legibilidade em corpo pequeno |

Peso máximo 600. Todas são livres (licença OFL).

## 4. Logo e iconografia

**Logo:** uma pena atravessando na diagonal uma coroa de louros (imagem original em anexo, ainda não versionada no repositório → salvar em `assets/logo/`). Versão principal: traço gold-500 sobre midnight-900. Versão clara: midnight-900 sobre papyrus. Vetor monoline.

**Wordmark:** CLIO em Cinzel. Lockup horizontal (símbolo à esquerda) no header. O símbolo isolado serve de favicon e ícone de app.

### Mapa de ícones: um significado por símbolo
No original a coroa de louros tinha 5 significados e o pergaminho selado tinha 2. Proposta:

| Ação / conceito | Ícone | Observação |
|---|---|---|
| **Conquista (Coroa)** | coroa de louros preenchida | **exclusivo**: não usar para mais nada além do logo |
| Avaliação | estrela de 5 pontas (com meia-estrela) | |
| **Conteúdo com spoiler** | lacre de cera (selo) | "Selado: toque para abrir" |
| Adicionar à Biblioteca | rolo de pergaminho com "+" | antes era "pergaminho selado" |
| **Favoritar** | lamparina a óleo (*lucerna*) | ✅ D7; antes era coroa de louros |
| Escrever / anotar | pena | |
| Configurações | astrolábio | |
| Ranking / pódio | pedestal / coluna | |
| Acervo Livros | códice ou rolo | |
| Acervo Filmes (Anfiteatro) | máscara teatral | ✅ D5 |
| Acervo Séries (Crônicas) | tabuletas empilhadas | |
| *(futuro)* Acervo HQ/mangá (Frisos) | friso em relevo (faixa com figuras em sequência) | reservado; não desenhar na fase 1 |
| Catálogo (Museion) | colunata / pórtico de templo | ✅ D5 |
| Pergaminho do Tempo | rolo desenrolado na vertical | |
| Decoração | folhas de louro isoladas | só decorativo, nunca interativo |

O resto vem de um set linear consistente (estilo Lucide/Phosphor light), harmonizado com o traço dos ícones customizados.

## 5. Estados de interface
- **Vazio:** ilustração com elementos do logo e uma frase convidativa (nunca uma tela em branco).
- **Erro** e **offline**: faltavam no original. Mesmo tom, com uma ação clara ("tentar novamente", "suas alterações serão enviadas quando voltar a conexão").
- **Carregando:** skeletons nas cores de `surface`, sem spinner dourado.
- **Movimento:** contido (fade e deslize curtos). A animação da coroa é a única "cerimônia". Respeitar `prefers-reduced-motion`.
