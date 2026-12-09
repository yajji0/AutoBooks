using System.Security.Cryptography;

namespace AutoBooks.Services;

public static class TemporaryPassword
{
    // 12 characters, letters and digits only. No 0, O, 1, l or I.
    private const string Alphabet = "abcdefghijkmnopqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public static string Create()
    {
        var characters = new char[12];

        for (var i = 0; i < characters.Length; i++)
        {
            characters[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
        }

        return new string(characters);
    }
}
