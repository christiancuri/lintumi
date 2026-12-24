namespace Lintumi.Core.Tests;

public sealed class DetectorTests
{
    // The cases of CodeDetectorTest.kt and DetectorTests.swift. Change them all.
    [Theory]
    [InlineData("482913", "Seu código de verificação é 482913. Não compartilhe.")]
    [InlineData("482913", "482913 is your Example verification code.")]
    [InlineData("123456", "Your code: 123-456")]
    [InlineData("123456", "Código 123 456 para entrar")]
    [InlineData("847201", "G-847201 is your Google verification code.")]
    [InlineData("5521", "Banco: token 5521 para compra de R$ 150,00 no cartao final 9876")]
    [InlineData("A7K29Q", "Use o código A7K29Q para confirmar")]
    [InlineData("907214", "<#> 907214 é seu código de acesso\nFA+9qCX9VSu")]
    [InlineData("334455", "Your OTP is 334455. Valid for 10 minutes. Call 1800 1234")]
    public void Finds_codes(string expected, string text) => Assert.Equal(expected, CodeDetector.Find(text));

    [Theory]
    [InlineData("Compra aprovada de R$ 1500 no cartao final 1234 em 12/10/2026")]
    [InlineData("Sua fatura vence dia 10/11/2026. Valor: R$ 2345,67")]
    [InlineData("Oi, chego 1830")]
    [InlineData("Pedido 829103 saiu para entrega. Verifique em https://ex.com/a/829103")]
    [InlineData("Use o cupom PROMO20 e ganhe 5000 pontos com seu login")]
    [InlineData("")]
    public void Ignores_other_numbers(string text) => Assert.Null(CodeDetector.Find(text));

    [Fact]
    public void Emoji_does_not_move_the_positions() => Assert.Equal("482913", CodeDetector.Find("🐦🐦 código 482913 🐦"));

    [Fact]
    public void Broken_text_does_not_throw()
    {
        foreach (var odd in "\uD83D\uDC26\uFFFE\uFFFF\u0301\0")
        {
            Assert.Equal("482913", CodeDetector.Find($"{odd} code {odd} 482913 {odd}"));
        }
    }

    [Fact]
    public void Shows_six_digits_in_two_halves()
    {
        Assert.Equal("482 913", CodeDetector.Display("482913"));
        Assert.Equal("7305", CodeDetector.Display("7305"));
        Assert.Equal("A7K29Q", CodeDetector.Display("A7K29Q"));
    }

    [Theory]
    [InlineData("Tap to sign in to Pixwave: https://pixwave.example/login/abc", "https://pixwave.example/login/abc")]
    [InlineData("Para entrar: https://pixwave.example/entrar?t=1", "https://pixwave.example/entrar?t=1")]
    [InlineData("Sign in (https://pixwave.example/login/abc).", "https://pixwave.example/login/abc")]
    [InlineData("Sign in: https://pixwave.example/login/a_b-c_", "https://pixwave.example/login/a_b-c_")]
    [InlineData("Help: https://pixwave.example/help. Log in: HTTPS://pixwave.example/auth?a=1&b=2", "https://pixwave.example/auth?a=1&b=2")]
    public void Finds_sign_in_links(string text, string expected) => Assert.Equal(expected, LinkDetector.Find(text)?.AbsoluteUri);

    [Theory]
    [InlineData("Sign in: http://pixwave.example/login/abc")]
    [InlineData("Your parcel: https://correio.example/track/login1")]
    [InlineData("Sign in at the desk. Map: https://maps.example/a")]
    [InlineData("Sign in https://pixwave.example@evil.example/login")]
    [InlineData("Sign in https://pixwave.example\\@evil.example/login")]
    [InlineData("Sign in https://")]
    public void Ignores_other_links(string text) => Assert.Null(LinkDetector.Find(text));
}
