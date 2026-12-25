import type { SiteContent } from "./en.ts";

/** Brazilian Portuguese. */
export const pt: SiteContent = {
  lang: "pt-BR",
  base: "/pt-br",
  otherLanguage: { lang: "en", name: "English", base: "" },
  meta: {
    title: "lintumi: as mensagens do seu celular, no computador",
    description:
      "Um app de SMS para Android. Leia, responda e copie códigos em qualquer navegador, no Mac ou no Windows, com criptografia de ponta a ponta.",
  },
  nav: {
    codes: "Códigos",
    privacy: "Privacidade",
    download: "Baixar",
    openApp: "Abrir na web",
  },
  hero: {
    title: "As mensagens do seu celular, no computador",
    text: "O lintumi é um app de SMS para Android. Leia, responda e copie códigos em qualquer navegador, no Mac ou no Windows, sem tirar o celular do bolso.",
  },
  android: {
    apk: {
      top: "APK, ainda fora do Google Play",
      main: "Baixar para Android",
    },
    test: { top: "No Google Play", main: "Participe do teste" },
    playTop: "Disponível no",
    playLabel: "Disponível no Google Play",
    trademark:
      "Google Play e o logotipo do Google Play são marcas registradas da Google LLC.",
  },
  computers: { mac: "Baixar para Mac", windows: "Baixar para Windows" },
  mock: {
    messages: "Mensagens",
    search: "Buscar pessoas e mensagens",
    filters: ["Todas", "Não lidas", "Pessoas", "Códigos"],
    codeFrom: "Banco Aurora, agora mesmo",
    copy: "Copiar",
    newText: "Nova mensagem",
    where: "lintumi.com, no seu computador",
    placeholder: "Mensagem para Marina",
    chat: [
      { mine: false, text: "Na minha. Achei a receita que a sua mãe fazia" },
      { mine: false, text: "Você traz aquele azeite bom?" },
      { mine: true, text: "Já está na sacola" },
      { mine: true, text: "Pode ser às 7? Saio do trabalho às 6" },
      { mine: false, text: "Perfeito, até as 7 então" },
    ],
    dad: "Pai",
    weekday: "qua",
    last: {
      marina: "Perfeito, até as 7 então",
      bank: "482 913 é o seu código de acesso",
      dad: "Você comprou as passagens?",
      pixwave: "Use 7305 para entrar",
      tomas: "Você: Mando hoje à noite",
      parcel: "Sua encomenda chega hoje, das 14h às 18h",
      unknown: "Oi, a bicicleta ainda está à venda?",
      clinic: "Consulta segunda às 9h30. Responda SIM",
    },
  },
  codes: {
    title: "O código aparece onde você vai digitar",
    text: "Quando um banco ou um site manda um código por SMS, um pequeno cartão aparece no seu Mac ou PC com Windows. Um clique copia. A área de transferência se limpa sozinha 90 segundos depois.",
    enter: "Digite seu código de acesso",
    from: "Banco Aurora, no Trabalho",
    copy: "Copiar código",
  },
  steps: {
    title: "Pronto em três passos",
    install: {
      title: "Instale no seu Android",
      released: "Baixe o lintumi no Google Play e escolha-o como app de SMS.",
      test: "Participe do teste no Google Play, instale o lintumi e escolha-o como app de SMS.",
      apk: "Baixe o APK no GitHub, instale e escolha o lintumi como app de SMS. Ele ainda não está no Google Play, então o Android pede que você permita a instalação.",
    },
    open: {
      title: "Abra no computador",
      text: "Acesse lintumi.com em qualquer navegador ou instale o app. No Mac, ele precisa do macOS 26 e de um chip da Apple; no PC, do Windows 10 (versão 1809) ou mais novo, de 64 bits.",
    },
    scan: {
      title: "Leia o QR code",
      text: "Aponte o celular para a tela. Suas conversas aparecem.",
    },
  },
  privacy: {
    title: "Só os seus aparelhos podem ler",
    encrypted: {
      title: "Criptografia de ponta a ponta",
      text: "As mensagens são trancadas no celular e abertas nos aparelhos que você conecta. A chave nunca chega ao nosso servidor.",
    },
    unlink: {
      title: "Desconecte pelo celular",
      text: "Veja todos os navegadores e computadores conectados em uma lista e remova qualquer um deles.",
    },
    server: {
      title: "O que o servidor vê",
      text: "Quando uma mensagem passou, o tamanho dela e para qual dos seus aparelhos ela foi. Nunca o texto nem o número.",
    },
  },
  source: {
    title: "Código aberto, do começo ao fim",
    text: "Os apps para Android, Mac e Windows, o app web e o servidor estão no GitHub, com a licença AGPL. Veja como suas mensagens são criptografadas, relate um problema ou rode o seu próprio servidor.",
    button: "Ver o código no GitHub",
  },
  questions: {
    title: "Bom saber",
    list: [
      {
        question: "Meu celular precisa estar ligado?",
        answer:
          "Sim. Quem envia e recebe é o seu celular, então ele precisa estar ligado e com internet. O que você escreve enquanto ele está desligado sai quando ele voltar, por até um dia.",
      },
      {
        question: "Funciona com conversas RCS?",
        answer:
          "Não. O lintumi trabalha com SMS e MMS. Desative o RCS no Google Mensagens antes de trocar, para nenhuma mensagem se perder.",
      },
      {
        question: "Posso usar os dois SIMs?",
        answer:
          "Sim. Escolha o SIM de cada mensagem, no celular ou no computador.",
      },
      {
        question: "Por que o Windows mostra um aviso ao instalar?",
        answer:
          "O lintumi é novo, e o Windows avisa sobre apps que pouca gente instalou. Clique em “Mais informações” e confira se o fornecedor é Copera LLC, que assina o lintumi. Depois clique em “Executar assim mesmo”.",
      },
      {
        question: "Tem app para iPhone?",
        answer:
          "Não. O iOS não deixa outros apps lerem nem enviarem suas mensagens.",
      },
    ],
  },
  end: { title: "Deixe o celular onde ele está" },
  footer: {
    madeBy: "Feito por",
    privacy: "Privacidade",
    terms: "Termos",
    deleteAccount: "Excluir conta",
    source: "Código aberto no GitHub",
  },
  legal: { home: "Voltar ao lintumi" },
};
