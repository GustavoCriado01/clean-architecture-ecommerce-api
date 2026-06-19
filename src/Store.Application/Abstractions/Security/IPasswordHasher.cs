namespace Store.Application.Abstractions.Security;

/// <summary>
/// Hashes and verifies passwords. Implementation lives in Infrastructure so
/// the Application layer stays free of cryptographic primitives.
/// </summary>
public interface IPasswordHasher
{
    string Hash(string plainPassword);
    bool Verify(string plainPassword, string storedHash);

    /// <summary>
    /// Executa o mesmo trabalho criptográfico de um <see cref="Verify"/> contra um
    /// hash fictício e sempre retorna <c>false</c>. Usado nos fluxos de login
    /// quando o usuário não existe, para equalizar o tempo de resposta e mitigar
    /// enumeração por timing side-channel.
    /// </summary>
    bool VerifyDummy(string plainPassword);
}
