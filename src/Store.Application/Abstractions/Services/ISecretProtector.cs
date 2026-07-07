namespace Store.Application.Abstractions.Services;

/// <summary>
/// Cifra/decifra segredos para persistência em repouso (ADR-054). Usado para os
/// tokens OAuth do Melhor Envio, que nunca podem ficar em claro no banco.
///
/// <para>
/// Vive no namespace do "Vault" (junto de <see cref="IPaymentMethodVault"/>): o
/// Vault protege dado de cartão via alias; este protege segredo arbitrário via
/// criptografia simétrica autenticada (AES-GCM), determinística entre processos
/// (API e Worker compartilham a mesma chave), o que o Data Protection padrão não
/// garantiria pela separação de keyring por aplicação.
/// </para>
/// </summary>
public interface ISecretProtector
{
    /// <summary>Cifra <paramref name="plaintext"/> e devolve um envelope opaco (base64), seguro para persistir.</summary>
    string Protect(string plaintext);

    /// <summary>Decifra um envelope produzido por <see cref="Protect"/>. Lança se adulterado/chave errada.</summary>
    string Unprotect(string protectedValue);
}
