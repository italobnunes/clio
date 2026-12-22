import type { Metadata } from "next";
import Link from "next/link";
import { Contato, Responsavel } from "../contato";

export const metadata: Metadata = { title: "Termos de uso" };

/** Termos de uso, rascunho da entrega 1.15 (beta fechado, gratuito e sem fins comerciais). */
export default function PaginaTermos() {
  return (
    <>
      <h1>Termos de uso</h1>
      <p>
        Estes termos valem para quem usa o Clio, oferecido por <Responsavel />. Ao criar uma conta, você declara que leu e aceita
        estes termos e a <Link href="/privacidade">política de privacidade</Link>. Dúvidas: <Contato />.
      </p>

      <h2>1. O serviço</h2>
      <p>
        O Clio é um registro pessoal de livros, filmes e séries: o que você leu e assistiu, o progresso, as notas e as anotações. Ele
        está em <strong>beta</strong>: é gratuito, sem fins comerciais, e pode mudar, ganhar ou perder funções e ficar fora do ar
        para manutenção. Avisamos com antecedência sempre que uma mudança afetar os seus dados.
      </p>

      <h2>2. Conta</h2>
      <ul>
        <li>É preciso ter 16 anos ou mais.</li>
        <li>Os dados do cadastro precisam ser verdadeiros, e cada pessoa tem uma conta.</li>
        <li>
          Você é responsável por manter o acesso seguro (senha, e-mail e conta Google) e por avisar se suspeitar de uso indevido.
        </li>
      </ul>

      <h2>3. O que é seu</h2>
      <p>
        Registros, notas, anotações e imagens que você envia continuam sendo seus. Você nos autoriza a guardá-los e processá-los só
        para fazer o serviço funcionar para você (mostrar, calcular estatísticas, fazer cópias de segurança). Você pode exportar tudo
        ou excluir a conta quando quiser, em Configurações.
      </p>

      <h2>4. Catálogo</h2>
      <p>
        Os dados de filmes e séries vêm do TMDB e os de livros, da Open Library. Este produto usa a API do TMDB, mas não é endossado
        nem certificado pelo TMDB. As obras que você cadastra à mão ficam visíveis só para você até serem validadas, e precisam
        corresponder a obras reais.
      </p>

      <h2>5. O que não é permitido</h2>
      <ul>
        <li>Enviar imagens ou textos ilegais, que violem direitos de terceiros ou que sejam ofensivos.</li>
        <li>Tentar acessar contas ou dados de outras pessoas, ou burlar limites de segurança.</li>
        <li>Sobrecarregar o serviço ou copiar o catálogo em massa, por robôs ou de outro jeito.</li>
        <li>Usar o Clio para fins comerciais sem autorização.</li>
      </ul>

      <h2>6. Suspensão e encerramento</h2>
      <p>
        Podemos suspender ou encerrar contas que descumpram estes termos, avisando o motivo sempre que possível. Você pode encerrar a
        sua a qualquer momento, excluindo a conta. Se o Clio deixar de existir, avisaremos com pelo menos 30 dias de antecedência,
        tempo para exportar os seus dados.
      </p>

      <h2>7. Responsabilidade</h2>
      <p>
        Trabalhamos para manter o Clio no ar e os seus dados seguros, com cópias de segurança diárias, mas, por ser um beta gratuito,
        não garantimos disponibilidade contínua. Recomendamos exportar os dados de vez em quando. Nada nestes termos afasta os direitos
        que o Código de Defesa do Consumidor garante a você.
      </p>

      <h2>8. Mudanças nestes termos</h2>
      <p>
        Quando estes termos mudarem, a data da versão no fim da página muda junto e, se a mudança for relevante, avisamos por e-mail ou
        no app antes de ela valer. Continuar usando depois disso significa aceitar a nova versão; se não concordar, você pode exportar
        os seus dados e excluir a conta.
      </p>

      <h2>9. Lei e foro</h2>
      <p>Estes termos seguem a lei brasileira. Fica eleito o foro do seu domicílio.</p>
    </>
  );
}
