import type { Metadata } from "next";
import Link from "next/link";
import { Contato, Responsavel } from "../contato";

export const metadata: Metadata = { title: "Política de privacidade" };

/**
 * Política de privacidade (LGPD), rascunho da entrega 1.15. Descreve o que o Clio faz hoje; ao
 * mudar o tratamento de dados (perfil público, comunidade, agregados da D8), o texto muda junto.
 */
export default function PaginaPrivacidade() {
  return (
    <>
      <h1>Política de privacidade</h1>
      <p>
        O Clio é um registro pessoal de livros, filmes e séries. Esta política explica quais dados pessoais tratamos, para quê, com
        quem eles são compartilhados e como você exerce os seus direitos, conforme a Lei Geral de Proteção de Dados (Lei nº
        13.709/2018, a LGPD). A controladora dos dados é <Responsavel />, e o contato para qualquer assunto sobre os seus dados é{" "}
        <Contato />.
      </p>
      <p>
        <strong>Em resumo:</strong> tudo o que você registra é privado; não vendemos dados, não exibimos anúncios e não usamos
        rastreadores de terceiros; você pode baixar ou apagar tudo a qualquer momento.
      </p>

      <h2>Que dados tratamos</h2>
      <ul>
        <li>
          <strong>Conta:</strong> e-mail, senha (guardada só como hash, nunca em texto), a declaração de idade e o aceite destes
          documentos. Se você entra com o Google, recebemos dele o seu e-mail e um identificador da conta Google.
        </li>
        <li>
          <strong>Perfil:</strong> nome de usuário, nome de exibição, foto (se enviar), fuso horário e preferências (tema, avisos de
          spoiler, meta anual).
        </li>
        <li>
          <strong>Biblioteca:</strong> as obras que você registra, status, datas, progresso, notas, anotações e as obras que você
          cadastra.
        </li>
        <li>
          <strong>Dados técnicos:</strong> endereço IP e dados da requisição, usados para segurança (limitar tentativas de login) e
          para diagnosticar falhas. Ficam em registros técnicos guardados por pouco tempo e não são usados para traçar perfil.
        </li>
      </ul>

      <h2>Para que usamos e com qual base legal</h2>
      <ul>
        <li>
          <strong>Prestar o serviço</strong> (manter a conta, guardar a biblioteca, calcular as estatísticas e mandar os e-mails da
          conta, como confirmação, link de entrada e redefinição de senha): execução do contrato, os{" "}
          <Link href="/termos">termos de uso</Link> (LGPD art. 7º, V).
        </li>
        <li>
          <strong>Segurança e prevenção de abuso</strong> (limite de tentativas, bloqueio de conta, registros técnicos): legítimo
          interesse (art. 7º, IX), sempre no mínimo necessário.
        </li>
        <li>
          <strong>Cumprir obrigações legais</strong>, quando houver (art. 7º, II).
        </li>
      </ul>
      <p>Não usamos os seus dados para publicidade nem para treinar modelos de inteligência artificial.</p>

      <h2>O que é público</h2>
      <p>
        Nada. Registros, notas e anotações são privados por padrão, e nesta fase do Clio não existe perfil público. Se funções da
        comunidade forem lançadas (perfil público, listas públicas, notas da comunidade), elas serão opcionais e esta política será
        atualizada antes, com aviso.
      </p>

      <h2>Com quem compartilhamos</h2>
      <p>Só com fornecedores que operam o serviço por nossa conta, cada um com acesso ao estritamente necessário:</p>
      <ul>
        <li>
          <strong>Hospedagem e banco de dados</strong>, onde a aplicação e os dados ficam.
        </li>
        <li>
          <strong>Cloudflare (R2)</strong>, para guardar capas e fotos de perfil e as cópias de segurança do banco.
        </li>
        <li>
          <strong>Resend</strong>, para enviar os e-mails da conta (recebe o seu e-mail e o conteúdo da mensagem).
        </li>
        <li>
          <strong>Google</strong>, só se você escolher entrar com a conta Google.
        </li>
      </ul>
      <p>
        As buscas no catálogo consultam o TMDB e a Open Library com o termo buscado, sem nenhum dado que identifique você. Alguns
        desses fornecedores ficam fora do Brasil; a transferência internacional segue o art. 33 da LGPD, com fornecedores que
        oferecem garantias contratuais de proteção.
      </p>

      <h2>Cookies e dados no aparelho</h2>
      <p>
        Usamos só cookies necessários: dois de sessão (mantêm você conectado, inacessíveis a scripts) e um com o tema escolhido. Não
        há cookies de análise nem de publicidade. Para funcionar sem conexão, o app guarda no seu aparelho as páginas já abertas e as
        atualizações de progresso feitas sem rede; tudo isso é apagado quando você sai da conta.
      </p>

      <h2>Por quanto tempo guardamos</h2>
      <ul>
        <li>Os dados da conta e da biblioteca, enquanto a conta existir.</li>
        <li>O arquivo de exportação de dados, por 7 dias depois de pronto.</li>
        <li>
          Ao excluir a conta, os dados pessoais são apagados logo depois da confirmação. As cópias de segurança do banco são mantidas
          por até 30 dias e então descartadas, então é esse o prazo máximo para que os dados sumam também delas.
        </li>
        <li>Registros técnicos, pelo tempo curto necessário para segurança e diagnóstico.</li>
      </ul>

      <h2>Seus direitos</h2>
      <p>Pela LGPD (art. 18), você pode, a qualquer momento:</p>
      <ul>
        <li>
          <strong>Acessar e levar os seus dados:</strong> em Configurações, “Exportar meus dados” gera um arquivo com tudo (JSON e
          planilhas).
        </li>
        <li>
          <strong>Corrigir:</strong> perfil, e-mail e senha se editam em Configurações; registros e anotações, na própria biblioteca.
        </li>
        <li>
          <strong>Excluir:</strong> em Configurações, “Excluir conta” apaga a conta e os dados pessoais.
        </li>
        <li>
          <strong>Pedir informações</strong> sobre o tratamento e com quem os dados são compartilhados, ou se opor a um tratamento
          baseado em legítimo interesse, pelo e-mail <Contato />.
        </li>
      </ul>
      <p>
        Respondemos em até 15 dias. Você também pode reclamar à Autoridade Nacional de Proteção de Dados (ANPD).
      </p>

      <h2>Segurança</h2>
      <p>
        Conexões sempre cifradas (HTTPS), senhas com hash, sessões curtas com renovação, cópias de segurança diárias e acesso
        restrito aos dados. Se acontecer um incidente de segurança que possa afetar você, avisamos você e a ANPD, como a lei pede.
      </p>

      <h2>Idade mínima</h2>
      <p>O Clio é para pessoas com 16 anos ou mais, declarado no cadastro.</p>

      <h2>Mudanças nesta política</h2>
      <p>
        Quando esta política mudar, a data da versão no fim da página muda junto e, se a mudança for relevante, avisamos por e-mail ou
        no app antes de ela valer.
      </p>
    </>
  );
}
