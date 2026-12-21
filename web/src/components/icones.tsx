import {
  Compass,
  Drama,
  Feather,
  Layers,
  Landmark,
  LayoutGrid,
  LibraryBig,
  List,
  LogOut,
  MapPinOff,
  Plus,
  Scroll,
  Search,
  Stamp,
  TriangleAlert,
  X,
  UserRound,
  type LucideIcon,
} from "lucide-react";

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
  grade: LayoutGrid,
  lista: List,
  // Acervos (docs/02, mapa de ícones)
  livro: Scroll, // rolo (Rolos de Pergaminho)
  filme: Drama, // máscara teatral (Anfiteatro)
  serie: Layers, // tabuletas empilhadas (Crônicas)
} satisfies Record<string, LucideIcon>;

export type NomeIcone = keyof typeof Icones;
