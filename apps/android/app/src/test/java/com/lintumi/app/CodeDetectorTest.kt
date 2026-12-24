package com.lintumi.app

import com.lintumi.app.sms.CodeDetector
import org.junit.Assert.assertEquals
import org.junit.Test

class CodeDetectorTest {
    private fun check(expected: String?, text: String) = assertEquals(text, expected, CodeDetector.find(text))

    @Test fun findsCodes() {
        check("482913", "Seu código de verificação é 482913. Não compartilhe.")
        check("482913", "482913 is your Example verification code.")
        check("123456", "Your code: 123-456")
        check("123456", "Código 123 456 para entrar")
        check("847201", "G-847201 is your Google verification code.")
        check("5521", "Banco: token 5521 para compra de R$ 150,00 no cartao final 9876")
        check("A7K29Q", "Use o código A7K29Q para confirmar")
        check("907214", "<#> 907214 é seu código de acesso\nFA+9qCX9VSu")
        check("334455", "Your OTP is 334455. Valid for 10 minutes. Call 1800 1234")
    }

    @Test fun ignoresOtherNumbers() {
        check(null, "Compra aprovada de R$ 1500 no cartao final 1234 em 12/10/2026")
        check(null, "Sua fatura vence dia 10/11/2026. Valor: R$ 2345,67")
        check(null, "Oi, chego 1830")
        check(null, "Pedido 829103 saiu para entrega. Verifique em https://ex.com/a/829103")
        check(null, "Use o cupom PROMO20 e ganhe 5000 pontos com seu login")
    }
}
