import {
  Compass,
  Feather,
  Landmark,
  LibraryBig,
  LogOut,
  MapPinOff,
  Plus,
  Search,
  TriangleAlert,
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
} satisfies Record<string, LucideIcon>;

export type NomeIcone = keyof typeof Icones;
