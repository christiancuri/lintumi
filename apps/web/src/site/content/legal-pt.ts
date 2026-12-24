import type { LegalPages } from "./legal-en.ts";

/** Drafts: see legal-en.ts. */
export const legalPt: LegalPages = {
  privacy: {
    title: "Política de privacidade",
    description: "O que o servidor do lintumi guarda e o que ele não vê.",
    draftNote:
      "Este é um rascunho, não uma política em vigor. Ele descreve o que o software faz hoje. Ainda faltam: quem é responsável pelo serviço, como falar com essa pessoa, onde ficam os servidores, a base legal e os seus direitos segundo a lei, e uma revisão jurídica.",
    sections: [
      {
        title: "O que não conseguimos ver",
        text: "Seu celular criptografa o texto das mensagens, os números de telefone, os nomes dos contatos e os arquivos antes de eles saírem dele. A chave vai do celular para cada aparelho conectado por meio de um QR code. Ela nunca é enviada ao nosso servidor de uma forma que ele consiga ler.",
      },
      {
        title: "O que o servidor guarda",
        points: [
          "Seu e-mail. Se você entra com senha, essa senha apenas como hash (argon2id). Se você entra com o Google, o identificador da sua conta do Google, e nenhuma senha.",
          "De cada aparelho: se é um celular, um navegador, um Mac ou um PC com Windows, o nome (como “Chrome no macOS”), quando foi conectado, quando esteve ativo pela última vez, a chave pública e, nos celulares, um identificador daquela instalação.",
          "De cada mensagem: quando foi enviada ou recebida, se entrou ou saiu, se foi lida, a situação da entrega, o tamanho e um identificador que agrupa a conversa sem dizer com quem ela é. O conteúdo é criptografado.",
          "Contatos e anexos, criptografados. Conseguimos ver quantos são e o tamanho deles.",
          "De cada pedido que um aparelho conectado faz ao seu celular: se é para enviar, marcar como lida ou excluir, quando foi feito, por qual aparelho e como terminou. O conteúdo é criptografado.",
          "Para cada aparelho conectado: cópias da sua chave, trancadas para que só aquele aparelho consiga abrir.",
          "As sessões abertas, apenas como hashes.",
        ],
      },
      {
        title: "Registros e endereços de rede",
        text: "Os registros do servidor têm identificadores, contagens, situações e durações, nunca conteúdo, números, e-mails ou chaves. Seu endereço IP fica na memória por pouco tempo, para limitar quantas vezes um endereço pode tentar entrar ou conectar um aparelho. Ele não é gravado no banco de dados.",
      },
      {
        title: "Google",
        text: "Se você escolhe entrar com o Google, ele confirma ao nosso servidor quem você é. Do que ele envia, guardamos apenas o seu e-mail e o identificador da sua conta.",
      },
      {
        title: "No seu navegador",
        text: "O app web guarda suas mensagens criptografadas neste navegador, com uma chave que os scripts podem usar, mas não copiar. Desconectar apaga tudo. Ele lembra o idioma e o tema que você escolheu. Não há cookies, nem ferramentas de análise, nem nada carregado de outras empresas.",
      },
      {
        title: "No seu Mac",
        text: "O app para Mac guarda sua chave nas Chaves do macOS e suas mensagens criptografadas no disco. Horários, identificadores e quais mensagens foram lidas não são criptografados ali. A cada hora ele pergunta ao nosso servidor se há uma versão nova.",
      },
      {
        title: "No seu PC com Windows",
        text: "O app para Windows guarda sua chave protegida pela sua conta do Windows (DPAPI) e suas mensagens criptografadas no disco. Horários, identificadores e quais mensagens foram lidas não são criptografados ali. A cada hora ele pergunta ao nosso servidor se há uma versão nova.",
      },
      {
        title: "Um limite que você deve conhecer",
        text: "O próprio app web é servido por nós. A criptografia protege suas mensagens de quem ler nosso banco de dados, mas você confia que vamos entregar o código certo cada vez que abre a página.",
      },
      {
        title: "Exclusão",
        points: [
          "Uma mensagem que você exclui no celular é excluída do servidor. Fica uma marca vazia com o identificador dela, para que seus outros aparelhos também a excluam.",
          "Desconectar um aparelho encerra o acesso dele na hora, e seu celular cria uma nova chave para o que vier depois.",
          "Excluir sua conta, no app para Android, apaga tudo o que está acima do banco de dados do servidor. As mensagens do seu celular continuam nele.",
        ],
      },
    ],
  },
  terms: {
    title: "Termos de uso",
    description: "O que o lintumi faz e do que ele depende.",
    draftNote:
      "Este é um rascunho, não um contrato em vigor. Ele descreve como o serviço funciona hoje. Ainda faltam: quem presta o serviço, a lei que se aplica, as responsabilidades e uma revisão jurídica.",
    sections: [
      {
        title: "O que é o lintumi",
        text: "Um app de SMS para Android que você também pode usar em um navegador, em um Mac ou em um PC com Windows. Quem envia e recebe cada mensagem é o seu celular, com o seu número e o seu plano. O que a sua operadora cobra por mensagem continua valendo.",
      },
      {
        title: "Sua conta e seus aparelhos",
        points: [
          "A conta é criada no app para Android, com e-mail e senha ou com o Google, e mantém a forma de entrar com que foi criada. Ela tem um celular ativo e até 20 aparelhos conectados.",
          "Um aparelho conectado pode ler suas mensagens e enviar pelo seu celular. Conecte só aparelhos seus e desconecte os que você não usa mais.",
          "Não conseguimos recuperar suas mensagens nem sua chave. Se você perder um aparelho, conecte outro e o celular envia as mensagens de novo.",
        ],
      },
      {
        title: "Do que ele depende",
        points: [
          "Seu celular precisa estar ligado e com internet. Uma mensagem escrita em outro aparelho espera por até 24 horas e depois expira sem ser enviada.",
          "“Entregue” é o que a sua operadora informa, e nem todas informam.",
          "Se o celular parar no meio de um envio, o lintumi avisa que não sabe se a mensagem saiu e não a envia de novo sozinho.",
          "O lintumi funciona com SMS e MMS, não com RCS.",
        ],
      },
      {
        title: "O software",
        text: "O lintumi é software livre sob a GNU Affero General Public License, versão 3. Como diz a licença, ele não tem garantia.",
      },
      {
        title: "Saída",
        text: "Você pode excluir sua conta no app para Android quando quiser. Isso apaga seus dados do banco de dados do servidor. As mensagens do seu celular continuam nele.",
      },
    ],
  },
};
