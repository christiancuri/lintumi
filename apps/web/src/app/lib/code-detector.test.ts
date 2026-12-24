import { describe, expect, it } from "vitest";

import { displayCode, findCode } from "./code-detector.ts";

/** The same cases as the phone's CodeDetectorTest.kt. */
describe("findCode", () => {
  it.each([
    ["482913", "Seu código de verificação é 482913. Não compartilhe."],
    ["482913", "482913 is your Example verification code."],
    ["123456", "Your code: 123-456"],
    ["123456", "Código 123 456 para entrar"],
    ["847201", "G-847201 is your Google verification code."],
    ["5521", "Banco: token 5521 para compra de R$ 150,00 no cartao final 9876"],
    ["A7K29Q", "Use o código A7K29Q para confirmar"],
    ["907214", "<#> 907214 é seu código de acesso\nFA+9qCX9VSu"],
    ["334455", "Your OTP is 334455. Valid for 10 minutes. Call 1800 1234"],
  ])("finds %s", (code, text) => {
    expect(findCode(text)).toBe(code);
  });

  it.each([
    "Compra aprovada de R$ 1500 no cartao final 1234 em 12/10/2026",
    "Sua fatura vence dia 10/11/2026. Valor: R$ 2345,67",
    "Oi, chego 1830",
    "Pedido 829103 saiu para entrega. Verifique em https://ex.com/a/829103",
    "Use o cupom PROMO20 e ganhe 5000 pontos com seu login",
  ])("ignores %j", (text) => {
    expect(findCode(text)).toBeNull();
  });
});

describe("displayCode", () => {
  it.each([
    ["482913", "482 913"],
    ["12345678", "1234 5678"],
    ["7305", "7305"],
    ["A7K29Q", "A7K29Q"],
  ])("%s as %s", (code, shown) => {
    expect(displayCode(code)).toBe(shown);
  });
});
