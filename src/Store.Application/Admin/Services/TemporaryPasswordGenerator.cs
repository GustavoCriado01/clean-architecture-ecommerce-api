using System.Security.Cryptography;

namespace Store.Application.Admin.Services;

/// <summary>
/// Gera senhas temporárias para usuários admin (criação e reset). A senha sempre
/// satisfaz a política forte (minúscula, maiúscula, dígito e símbolo, 8+) — a mesma
/// exigida no <c>ChangeAdminPasswordCommand</c> — e é retornada uma única vez ao
/// Administrador. Nunca é persistida em claro; só o hash vai ao banco.
/// </summary>
public static class TemporaryPasswordGenerator
{
    private const string Lower = "abcdefghijkmnopqrstuvwxyz";   // sem 'l'
    private const string Upper = "ABCDEFGHJKLMNPQRSTUVWXYZ";    // sem 'I', 'O'
    private const string Digits = "23456789";                   // sem '0', '1'
    private const string Symbols = "!@#$%&*?";
    private const int Length = 16;

    public static string Generate()
    {
        var all = Lower + Upper + Digits + Symbols;

        // Garante pelo menos um de cada classe, completa o resto e embaralha.
        var chars = new List<char>(Length)
        {
            Pick(Lower),
            Pick(Upper),
            Pick(Digits),
            Pick(Symbols),
        };
        while (chars.Count < Length)
            chars.Add(Pick(all));

        Shuffle(chars);
        return new string(chars.ToArray());
    }

    private static char Pick(string set) => set[RandomNumberGenerator.GetInt32(set.Length)];

    private static void Shuffle(IList<char> list)
    {
        for (var i = list.Count - 1; i > 0; i--)
        {
            var j = RandomNumberGenerator.GetInt32(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }
}
