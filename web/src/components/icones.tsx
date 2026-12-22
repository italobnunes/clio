import {
  Check,
  Compass,
  Download,
  Drama,
  Feather,
  Layers,
  Landmark,
  LayoutGrid,
  LibraryBig,
  List,
  LogOut,
  MapPinOff,
  Hourglass,
  Plus,
  Scroll,
  ScrollText,
  Search,
  Stamp,
  Star,
  ImageUp,
  TriangleAlert,
  X,
  UserRound,
  WifiOff,
  createLucideIcon,
  type LucideIcon,
} from "lucide-react";

/** Lucerna: lamparina a óleo romana, de perfil (favoritar, D7). Traço no padrão do Lucide. */
const Lucerna = createLucideIcon("lucerna", [
  ["path", { d: "M4 14.5C4 12.6 7.1 11.5 11 11.5c2.4 0 4.5.4 5.8 1.1L21 13.5l-3 2.2c-1.3 1.1-4 1.8-7 1.8-3.9 0-7-1.1-7-3Z", key: "corpo" }],
  ["path", { d: "M8 17.3 7 20h8l-1-2.7", key: "pe" }],
  ["path", { d: "M4.3 13.4C2.4 13 1.9 11 3.4 10.4", key: "alca" }],
  ["path", { d: "M20 10.5c-1-.8-1.2-2.2 0-4 1.2 1.8 1 3.2 0 4Z", key: "chama" }],
  ["path", { d: "M10 11.6v-1h2v1", key: "bocal" }],
]);

/**
 * Um significado por símbolo (docs/02 §4). Por enquanto vêm do Lucide; os ícones
 * customizados da identidade (colunata, astrolábio, rolos…) substituem estes aqui,
 * sem mexer em quem usa.
 */
export const Icones = {
  biblioteca: LibraryBig,
  catalogo: Landmark, // colunata / pórtico (Museion)
  registrar: Plus,
  perfil: UserRound,
  buscar: Search,
  configuracoes: Compass, // provisório: o desenho definitivo é um astrolábio
  sair: LogOut,
  anotar: Feather,
  erro: TriangleAlert,
  naoEncontrado: MapPinOff,
  remover: X,
  adicionar: Plus,
  selo: Stamp, // lacre de cera: conteúdo com spoiler (docs/02, mapa de ícones)
  favorito: Lucerna, // lucerna (D7)
  estrela: Star,
  imagem: ImageUp,
  grade: LayoutGrid,
  lista: List,
  pergaminho: ScrollText, // rolo desenrolado na vertical (Pergaminho do Tempo)
  baixar: Download,
  concluido: Check,
  semConexao: WifiOff,
  clepsidra: Hourglass, // provisório: o desenho definitivo é uma clepsidra (relógio de água)
  // Acervos (docs/02, mapa de ícones)
  livro: Scroll, // rolo (Rolos de Pergaminho)
  filme: Drama, // máscara teatral (Anfiteatro)
  serie: Layers, // tabuletas empilhadas (Crônicas)
} satisfies Record<string, LucideIcon>;

export type NomeIcone = keyof typeof Icones;
