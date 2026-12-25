import type { LegalPages } from "./legal-en.ts";

/** See legal-en.ts. */
export const legalPt: LegalPages = {
  privacy: {
    title: "Política de privacidade",
    description:
      "O que o lintumi lê no seu celular, o que o servidor guarda e o que ele não vê.",
    note: "Em vigor desde 25 de dezembro de 2026. A Firebolt Solutions oferece o lintumi e é responsável pelos seus dados (a “controladora”, nas palavras da lei). Escreva para [contato@firebolt.solutions](mailto:contato@firebolt.solutions).",
    sections: [
      {
        title: "Em resumo",
        points: [
          "O lintumi é um app de SMS. Sozinho, ele funciona sem conta e não nos envia nada.",
          "Suas mensagens só saem do celular depois que você concorda, em uma tela do app, e conecta um aparelho. Elas saem criptografadas, e nós não temos a chave.",
          "Não vendemos dados. Não há anúncios nem ferramentas de análise, nem nos apps nem neste site.",
        ],
      },
      {
        title: "O que o app para Android lê no seu celular",
        points: [
          "SMS e MMS: para mostrar, receber, enviar e excluir suas mensagens, que é o trabalho de um app de SMS.",
          "Contatos: para mostrar de quem é cada mensagem e deixar você escolher para quem escrever. As fotos dos contatos aparecem no celular e nunca são enviadas.",
          "Seu número de telefone e seus chips (SIM): a operadora e o número de cada um, para não incluir você na lista de pessoas de uma mensagem em grupo, para mostrar em qual chip uma mensagem chegou e para você escolher qual chip envia.",
          "Câmera: para ler o QR code que conecta um aparelho. A imagem é lida no celular e não é guardada nem enviada.",
        ],
      },
      {
        title: "Quando algo sai do seu celular",
        text: "Criar uma conta nos envia o que uma conta precisa ter, listado abaixo, e nenhuma mensagem. As mensagens só começam a subir quando você concordou com isso e há pelo menos um aparelho conectado. Aí o celular envia as mensagens do período que você escolheu nas configurações (de 30 dias a um ano), os anexos delas, os nomes dos contatos dessas conversas e, de cada um dos seus chips, a operadora, o número e o nome que você dá a ele. Tudo vai criptografado, para os seus aparelhos conectados mostrarem. Ele nunca envia o resto da sua lista de contatos.",
      },
      {
        title: "O que não conseguimos ver",
        text: "Seu celular criptografa o texto das mensagens, os números de telefone, os nomes dos contatos, a operadora, o número e o nome dos seus chips e os arquivos antes de eles saírem dele. A chave vai do celular para cada aparelho conectado por meio de um QR code. Ela nunca é enviada ao nosso servidor de uma forma que ele consiga ler.",
      },
      {
        title: "O que o servidor consegue ler",
        points: [
          "Seu e-mail. Se você entra com senha, essa senha apenas como hash (argon2id). Se você entra com o Google, o identificador da sua conta do Google, e nenhuma senha.",
          "De cada aparelho: se é um celular, um navegador, um Mac ou um PC com Windows, o nome (como “Chrome no macOS”, ou a marca e o modelo do celular), quando foi conectado, quando esteve ativo pela última vez, a chave pública e, nos celulares, um identificador daquela instalação.",
          "De cada mensagem: quando foi enviada ou recebida, se entrou ou saiu, se foi lida, a situação da entrega, o tamanho e um identificador que agrupa a conversa sem dizer com quem ela é. O conteúdo é criptografado.",
          "Contatos e anexos, criptografados. Conseguimos ver quantos são, o tamanho deles e a qual mensagem um anexo pertence.",
          "Chips, criptografados. Conseguimos ver apenas quantos registros de chip existem e o tamanho deles.",
          "De cada pedido que um aparelho conectado faz ao seu celular: se é para enviar, marcar como lida ou excluir, quando foi feito, por qual aparelho e como terminou. O conteúdo é criptografado.",
          "Para cada aparelho conectado: cópias da sua chave, trancadas para que só aquele aparelho consiga abrir.",
          "As sessões abertas, apenas como hashes.",
        ],
      },
      {
        title: "Registros e endereços de rede",
        text: "Cada parte do servidor guarda no máximo 3 arquivos de registro de 10 MB, e as linhas novas apagam as mais antigas. As linhas têm identificadores, contagens, situações e durações, nunca o conteúdo das mensagens, números de telefone, e-mails ou chaves. Quando uma parte do servidor não responde, a linha sobre esse erro pode ter o endereço IP e o navegador do pedido. Seu endereço IP e o e-mail com que alguém tenta entrar também ficam na memória por pouco tempo, para limitar tentativas repetidas. O endereço IP não é gravado no banco de dados.",
      },
      {
        title: "Por que usamos, e a base legal",
        text: "Estas são as bases da Lei Geral de Proteção de Dados (LGPD). A lei europeia (GDPR) tem as mesmas três.",
        points: [
          "Para prestar o serviço que você pediu (contrato): sua conta, seus aparelhos e a passagem das mensagens criptografadas entre eles.",
          "Porque você concordou (consentimento): o envio das suas mensagens, dos anexos, dos nomes de contatos e da operadora, do número e do nome dos seus chips, criptografados, do celular para o servidor. Você pode mudar de ideia quando quiser.",
          "Para manter o serviço seguro (legítimo interesse): os limites de tentativas e os registros para encontrar erros e abusos.",
        ],
      },
      {
        title: "Quem trata dados para nós",
        points: [
          "Contabo GmbH, uma empresa da Alemanha: o servidor em que o lintumi roda.",
          "MongoDB Atlas, na Amazon Web Services: o banco de dados, com tudo o que está em “O que o servidor consegue ler”.",
          "Cloudflare: a rede na frente do servidor. Toda conexão passa por ela, então ela vê seu endereço IP e o que o servidor recebe, inclusive seu e-mail e sua senha quando você entra. O conteúdo das mensagens já chega ali criptografado, e a Cloudflare também não tem a chave.",
          "Google, só se você escolhe entrar com ele: ele confirma ao nosso servidor quem você é. Do que ele envia, guardamos apenas o seu e-mail e o identificador da sua conta.",
        ],
      },
      // Firebase: this section can go on its own, nothing else mentions it.
      {
        title: "Como acordamos o seu celular",
        text: "Quando um aparelho conectado pede algo, o Firebase Cloud Messaging, do Google, acorda o seu celular. O aviso que ele leva é vazio: não diz quem nem o quê. Para isso, o Google trata um token que identifica a instalação do app, e nosso servidor guarda esse token junto com os dados do seu celular até você sair ou excluir a conta.",
      },
      {
        title: "Mais ninguém",
        text: "Não entregamos seus dados a mais ninguém, a não ser que a lei nos obrigue. Mesmo assim, não temos a chave das suas mensagens.",
      },
      {
        title: "Dados em outros países",
        text: "O servidor fica em um provedor da Alemanha, e o banco de dados fica nos Estados Unidos (Virgínia). A Cloudflare e o Google trabalham em vários países. Por isso, se você está no Brasil, ou em outro lugar fora desses países, seus dados são transferidos para o exterior. O lintumi não funciona sem essa transferência. O que está nas suas mensagens vai criptografado aonde for.",
      },
      {
        title: "Por quanto tempo guardamos, e como é excluído",
        points: [
          "Conta e aparelhos: até você excluir a conta. Um aparelho que você desconecta é removido na hora.",
          "Mensagens e nomes de contatos: até você excluir a mensagem, ou ela ficar mais antiga que o período escolhido no celular. Na próxima sincronização do celular, a cópia criptografada é excluída do servidor. Uma marca vazia com o identificador dela fica até você excluir a conta, para que seus outros aparelhos também a excluam.",
          "Chips: até você excluir a conta. O registro criptografado fica mesmo depois que você tira o chip, para que as mensagens antigas ainda digam em qual deles chegaram.",
          "Sem nenhum aparelho conectado, ou com a sincronização desligada, o celular não fala com o servidor sobre suas mensagens. A cópia criptografada que já estava lá fica, mesmo que você exclua a mensagem no celular, até a sincronização voltar ou você excluir a conta.",
          "Anexos: excluídos do servidor junto com a mensagem. Um arquivo enviado de um aparelho conectado fica lá só para o celular buscar e é excluído em até 7 dias.",
          "Pedidos de aparelhos conectados: excluídos em até 7 dias depois de terminarem ou expirarem.",
          "Sessões abertas: 60 dias sem uso. Tentativas de conectar um aparelho: 5 minutos.",
          "Registros: até as linhas novas apagarem as antigas, como explicado acima.",
          "Sair da conta ou desinstalar o app não exclui a conta. [Excluir a conta](/pt-br/delete-account) apaga tudo o que o banco de dados do servidor tem sobre você. As mensagens do seu celular continuam nele.",
        ],
      },
      {
        title: "Seus direitos",
        text: "A LGPD, o GDPR e leis parecidas permitem que você:",
        points: [
          "saiba se temos dados seus, receba uma cópia e leve esses dados para outro lugar;",
          "corrija o que estiver errado;",
          "exclua os dados, ou peça para bloquear ou parar um uso com que não concorda;",
          "saiba com quem os compartilhamos;",
          "retire o seu consentimento. Desconecte seus aparelhos no app para Android e nenhuma mensagem nova sobe; exclua a conta para remover o que já está lá.",
        ],
      },
      {
        title: "Como usar esses direitos",
        text: "Escreva para [contato@firebolt.solutions](mailto:contato@firebolt.solutions) a partir do e-mail da sua conta. Respondemos em até 15 dias, sem custo. Não conseguimos abrir suas mensagens, então uma cópia delas só pode vir do seu celular. Se a nossa resposta não resolver, você pode reclamar à autoridade de proteção de dados: no Brasil, a ANPD; na Europa, a do seu país.",
      },
      {
        title: "Segurança",
        text: "Além da criptografia das mensagens, as conexões usam HTTPS, e senhas e sessões são guardadas apenas como hashes. Nenhum sistema está livre de falhas. Se um incidente puser seus dados em risco, avisaremos você e as autoridades como a lei exige.",
      },
      {
        title: "Um limite que você deve conhecer",
        text: "O próprio app web é servido por nós. A criptografia protege suas mensagens de quem ler nosso banco de dados, mas você confia que vamos entregar o código certo cada vez que abre a página.",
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
        title: "Crianças e adolescentes",
        text: "O lintumi não é para menores de 18 anos. Se você souber que um menor de 18 anos tem uma conta, escreva para nós e vamos excluí-la.",
      },
      {
        title: "Mudanças nesta política",
        text: "Quando ela mudar, o novo texto e a data aparecem aqui. Se a mudança afetar o que fazemos com seus dados, avisaremos você antes de ela valer e pediremos de novo o seu consentimento quando ele for necessário.",
      },
    ],
  },
  terms: {
    title: "Termos de uso",
    description: "O que o lintumi faz, do que ele depende e as regras.",
    note: "Em vigor desde 25 de dezembro de 2026. Quem oferece o lintumi é a Firebolt Solutions. Escreva para [contato@firebolt.solutions](mailto:contato@firebolt.solutions). Ao criar uma conta, você concorda com estes termos.",
    sections: [
      {
        title: "O que é o lintumi",
        text: "Um app de SMS para Android que você também pode usar em um navegador, em um Mac ou em um PC com Windows. Quem envia e recebe cada mensagem é o seu celular, com o seu número e o seu plano. O lintumi é gratuito. O que a sua operadora cobra por mensagem continua valendo.",
      },
      {
        title: "Sua conta e seus aparelhos",
        points: [
          "Você precisa ter 18 anos ou mais.",
          "A conta é criada no app para Android, com e-mail e senha ou com o Google, e mantém a forma de entrar com que foi criada. Ela tem um celular ativo e até 20 aparelhos conectados.",
          "Um aparelho conectado pode ler suas mensagens e enviar pelo seu celular. Conecte só aparelhos seus e desconecte os que você não usa mais.",
          "Não passe sua senha a ninguém. Não conseguimos recuperar a senha, nem suas mensagens, nem sua chave. Se você perder um aparelho, conecte outro e o celular envia as mensagens de novo.",
        ],
      },
      {
        title: "O que você não pode fazer",
        points: [
          "Enviar spam, golpes, ameaças ou qualquer outra coisa que a lei proíba.",
          "Usar o lintumi para ler ou enviar mensagens de outra pessoa sem a permissão dela.",
          "Atacar ou sobrecarregar o servidor, ou tentar entrar em contas que não são suas.",
        ],
      },
      {
        title: "Do que ele depende",
        points: [
          "Seu celular precisa estar ligado e com internet. Uma mensagem escrita em outro aparelho espera por até 24 horas e depois expira sem ser enviada.",
          "“Entregue” é o que a sua operadora informa, e nem todas informam.",
          "Se o celular parar no meio de um envio, o lintumi avisa que não sabe se a mensagem saiu e não a envia de novo sozinho.",
          "O lintumi funciona com SMS e MMS, não com RCS.",
          "Não conte com um aparelho conectado em uma emergência. Use o celular.",
        ],
      },
      {
        title: "Suas mensagens e seus dados",
        text: "Suas mensagens são suas. A [política de privacidade](/pt-br/privacy) diz o que guardamos e o que não conseguimos ver.",
      },
      {
        title: "O software",
        text: "Os apps e o servidor são software livre sob a GNU Affero General Public License, versão 3. Essa licença trata do que você faz com o código. Estes termos tratam do serviço que mantemos em lintumi.com.",
      },
      {
        title: "Sem garantia",
        text: "Trabalhamos para manter o lintumi no ar, mas não prometemos que ele nunca vai parar ou falhar, nem que toda mensagem vai chegar. Até onde a lei permite, o serviço é oferecido como está.",
      },
      {
        title: "Nossa responsabilidade",
        text: "Até onde a lei permite, não respondemos por prejuízos indiretos nem pelo que está fora do nosso controle, como falhas da sua operadora, do seu celular ou da sua conexão. Isso não limita nossa responsabilidade por danos que causarmos de propósito ou por culpa grave, nem nos casos em que a lei não permite limite.",
      },
      {
        title: "Saída",
        points: [
          "Você pode parar quando quiser e [excluir sua conta](/pt-br/delete-account). As mensagens do seu celular continuam nele.",
          "Podemos suspender ou encerrar uma conta que descumpra estes termos ou ponha em risco o serviço ou outras pessoas. Diremos o motivo, a não ser que a lei proíba, e você pode responder por e-mail.",
          "Se encerrarmos o serviço, avisaremos antes neste site. Suas mensagens continuam no seu celular.",
        ],
      },
      {
        title: "Mudanças nestes termos",
        text: "Quando eles mudarem, o novo texto e a data aparecem aqui. Se a mudança for importante para você, avisaremos antes de ela valer. Se você não concordar, pode excluir sua conta.",
      },
      {
        title: "A lei que se aplica",
        text: "A lei brasileira. Se você é consumidor, mantém todos os direitos que a lei lhe dá, inclusive os do Código de Defesa do Consumidor, e pode recorrer à Justiça do lugar onde mora. Nada nestes termos tira isso de você.",
      },
    ],
  },
  deleteAccount: {
    title: "Exclua sua conta",
    description:
      "Como excluir sua conta do lintumi e os dados dela, no app para Android ou por e-mail.",
    note: "Esta página trata do lintumi, o app de SMS para Android desenvolvido pela Firebolt Solutions, e da conta que você usa nele.",
    sections: [
      {
        title: "No app para Android",
        steps: [
          "Abra o lintumi no celular e toque no botão “Configurações”, no alto da lista de conversas.",
          "Em “Conta”, toque em “Excluir conta”.",
          "Se você entra com senha, digite a senha.",
          "Toque em “Excluir conta” para confirmar. Se você entra com o Google, escolha sua conta do Google em seguida.",
        ],
        text: "A conta é excluída na hora. Não dá para desfazer.",
      },
      {
        title: "Sem o app, ou sem a senha",
        steps: [
          "Escreva para [contato@firebolt.solutions](mailto:contato@firebolt.solutions) a partir do e-mail da sua conta.",
          "Diga que quer excluir sua conta do lintumi. Não envie sua senha.",
          "Podemos responder a esse endereço para ter certeza de que foi você quem pediu.",
        ],
        text: "Excluímos a conta e respondemos em até 15 dias.",
      },
      {
        title: "O que é excluído",
        points: [
          "Seu e-mail, e o hash da sua senha ou o identificador da sua conta do Google.",
          "Seu celular e todos os aparelhos conectados, com as sessões e as cópias trancadas da sua chave. Todos perdem o acesso.",
          "As cópias criptografadas das suas mensagens, dos anexos, dos nomes de contatos e dos dados dos seus chips, e os pedidos feitos por aparelhos conectados.",
        ],
      },
      {
        title: "O que fica",
        points: [
          "No nosso servidor, só os registros: no máximo 3 arquivos de 10 MB para cada parte do servidor, em que as linhas novas apagam as mais antigas. Eles não têm conteúdo de mensagens, números de telefone nem e-mails; uma linha sobre um erro pode ter um endereço IP.",
          "No seu celular, as suas mensagens. Elas são do celular, não da conta.",
        ],
      },
      {
        title: "Sem excluir a conta",
        text: "Uma mensagem que você exclui no celular também é excluída do servidor, com os anexos. Você pode desconectar qualquer aparelho no app. A [política de privacidade](/pt-br/privacy) tem os detalhes.",
      },
    ],
  },
};
