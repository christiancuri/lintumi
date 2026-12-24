import Foundation
import LintumiKit
import Testing

@Suite struct DetectorTests {
    // The cases of CodeDetectorTest.kt. Change both.
    @Test(arguments: [
        ("482913", "Seu código de verificação é 482913. Não compartilhe."),
        ("482913", "482913 is your Example verification code."),
        ("123456", "Your code: 123-456"),
        ("123456", "Código 123 456 para entrar"),
        ("847201", "G-847201 is your Google verification code."),
        ("5521", "Banco: token 5521 para compra de R$ 150,00 no cartao final 9876"),
        ("A7K29Q", "Use o código A7K29Q para confirmar"),
        ("907214", "<#> 907214 é seu código de acesso\nFA+9qCX9VSu"),
        ("334455", "Your OTP is 334455. Valid for 10 minutes. Call 1800 1234"),
    ])
    func findsCodes(expected: String, text: String) { #expect(CodeDetector.find(text) == expected) }

    @Test(arguments: [
        "Compra aprovada de R$ 1500 no cartao final 1234 em 12/10/2026",
        "Sua fatura vence dia 10/11/2026. Valor: R$ 2345,67",
        "Oi, chego 1830",
        "Pedido 829103 saiu para entrega. Verifique em https://ex.com/a/829103",
        "Use o cupom PROMO20 e ganhe 5000 pontos com seu login",
    ])
    func ignoresOtherNumbers(text: String) { #expect(CodeDetector.find(text) == nil) }

    @Test func emojiDoesNotMoveThePositions() { #expect(CodeDetector.find("🐦🐦 código 482913 🐦") == "482913") }

    @Test func showsSixDigitsInTwoHalves() {
        #expect(CodeDetector.display("482913") == "482 913")
        #expect(CodeDetector.display("7305") == "7305")
        #expect(CodeDetector.display("A7K29Q") == "A7K29Q")
    }

    @Test func findsSignInLinks() {
        #expect(LinkDetector.find("Tap to sign in to Pixwave: https://pixwave.example/login/abc")?.host() == "pixwave.example")
        #expect(LinkDetector.find("Para entrar: https://pixwave.example/entrar?t=1") != nil)
    }

    @Test(arguments: [
        "Sign in: http://pixwave.example/login/abc",
        "Your parcel: https://correio.example/track/login1",
        "Sign in at the desk. Map: https://maps.example/a",
        "Sign in https://pixwave.example@evil.example/login",
    ])
    func ignoresOtherLinks(text: String) { #expect(LinkDetector.find(text) == nil) }
}
