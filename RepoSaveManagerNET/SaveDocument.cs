using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace RepoSaveManagerNET;

/// <summary>
/// Reads R.E.P.O. saves into a mutable JSON tree and writes them back in Easy Save 3 format.
/// </summary>
internal sealed class SaveDocument
{
    // Easy Save 3 settings used by R.E.P.O.
    private const string Password = "Why would you want to cheat?... :o It's no fun. :') :'D";
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly byte[] original;
    private readonly bool compressed;

    private SaveDocument(byte[] original, bool compressed, JsonObject root)
    {
        this.original = original;
        this.compressed = compressed;
        Root = root;
    }

    public JsonObject Root { get; }
    // ES3 wraps top-level entries in objects whose "value" property contains the actual data.
    public JsonObject? Stats => StatGroup("runStats");

    public JsonObject? StatGroup(string key) =>
        Value("dictionaryOfDictionaries") is JsonObject groups ? groups[key] as JsonObject : null;

    public JsonNode? Value(string key) => (Root[key] as JsonObject)?["value"];

    public static SaveDocument Open(string path) => FromBytes(File.ReadAllBytes(path));

    internal static SaveDocument FromBytes(byte[] original)
    {
        const int blockSize = 16;
        if (original.Length < 2 * blockSize || original.Length % blockSize != 0)
            throw new InvalidDataException(UiLanguage.T("InvalidES3"));

        // The first AES block holds the IV. The remaining bytes are the encrypted payload.
        ReadOnlySpan<byte> iv = original.AsSpan(0, blockSize);
        using Aes aes = CreateCipher(iv);
        byte[] payload = aes.DecryptCbc(original.AsSpan(blockSize), iv);
        // Detect optional gzip compression from the decrypted payload's signature.
        bool compressed = payload.Length >= 2 && payload[0] == 0x1f && payload[1] == 0x8b;
        using var stream = new MemoryStream(payload);
        using var gzip = compressed ? new GZipStream(stream, CompressionMode.Decompress) : null;
        using var reader = new StreamReader((Stream?)gzip ?? stream);
        if (JsonNode.Parse(reader.ReadToEnd()) is not JsonObject root
            || (root["dictionaryOfDictionaries"] as JsonObject)?["value"] is not JsonObject)
            throw new InvalidDataException(UiLanguage.T("InvalidSave"));

        return new SaveDocument(original, compressed, root);
    }

    /// <summary>
    /// Checks whether the file still matches the bytes loaded when the editor was opened.
    /// </summary>
    public void VerifyUnchanged(string path)
    {
        if (!File.ReadAllBytes(path).AsSpan().SequenceEqual(original))
            throw new IOException(UiLanguage.T("SaveChanged"));
    }

    /// <summary>
    /// Writes the edited JSON using the original compression setting and a fresh IV.
    /// </summary>
    public void Write(string path)
    {
        byte[] payload = JsonSerializer.SerializeToUtf8Bytes(Root, JsonOptions);
        if (compressed)
        {
            using var stream = new MemoryStream();
            using (var gzip = new GZipStream(stream, CompressionLevel.Optimal, leaveOpen: true))
                gzip.Write(payload);
            payload = stream.ToArray();
        }

        byte[] iv = RandomNumberGenerator.GetBytes(16);
        using Aes aes = CreateCipher(iv);
        SaveFiles.WriteAtomically(path, [.. iv, .. aes.EncryptCbc(payload, iv)]);
    }

    private static Aes CreateCipher(ReadOnlySpan<byte> iv)
    {
        Aes aes = Aes.Create();
        // These key-derivation parameters match the game's ES3 reader. Changing them breaks compatibility.
        aes.Key = Rfc2898DeriveBytes.Pbkdf2(Password, iv, 100, HashAlgorithmName.SHA1, 16);
        return aes;
    }
}
