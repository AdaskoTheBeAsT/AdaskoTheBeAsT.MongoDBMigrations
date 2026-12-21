using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace AdaskoTheBeAsT.MongoDbMigrations.Test.TestDoubles;

internal static class PemKeyHelper
{
    public static X509Certificate2 CreateSelfSignedCertificate()
    {
#if NET8_0_OR_GREATER
        using var rsa = RSA.Create(2048);
#else
        using var rsa = new RSACryptoServiceProvider(2048);
#endif
        var request = new CertificateRequest(
            "CN=localhost",
            rsa,
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1);
        return request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
    }

    public static MemoryStream CreateUnencryptedRsaPrivateKeyStream()
    {
#if NET8_0_OR_GREATER
        using var rsa = RSA.Create(2048);
        var pem = rsa.ExportRSAPrivateKeyPem();
#else
        using var rsa = new RSACryptoServiceProvider(2048);
        var pkcs1Der = ExportPkcs1PrivateKeyDer(rsa.ExportParameters(includePrivateParameters: true));
        var pem = FormatPem("RSA PRIVATE KEY", pkcs1Der);
#endif
        return new MemoryStream(Encoding.ASCII.GetBytes(pem));
    }

    public static MemoryStream CreateEncryptedRsaPrivateKeyStream(string passphrase)
    {
#if NET8_0_OR_GREATER
        using var rsa = RSA.Create(2048);
        var pbeParameters = new PbeParameters(
            PbeEncryptionAlgorithm.Aes256Cbc,
            HashAlgorithmName.SHA256,
            iterationCount: 100_000);
        var pem = rsa.ExportEncryptedPkcs8PrivateKeyPem(passphrase, pbeParameters);
#else
        using var rsa = new RSACryptoServiceProvider(2048);
        var pkcs1Der = ExportPkcs1PrivateKeyDer(rsa.ExportParameters(includePrivateParameters: true));
        var pkcs8Der = WrapPkcs1InPkcs8(pkcs1Der);
        var encryptedDer = EncryptPkcs8Pbes2(pkcs8Der, passphrase);
        var pem = FormatPem("ENCRYPTED PRIVATE KEY", encryptedDer);
#endif
        return new MemoryStream(Encoding.ASCII.GetBytes(pem));
    }

#if !NET8_0_OR_GREATER
    private static byte[] ExportPkcs1PrivateKeyDer(RSAParameters p)
    {
        return EncodeSequence(
            EncodeInteger([0x00]),
            EncodePositiveInteger(p.Modulus!),
            EncodePositiveInteger(p.Exponent!),
            EncodePositiveInteger(p.D!),
            EncodePositiveInteger(p.P!),
            EncodePositiveInteger(p.Q!),
            EncodePositiveInteger(p.DP!),
            EncodePositiveInteger(p.DQ!),
            EncodePositiveInteger(p.InverseQ!));
    }

    private static byte[] WrapPkcs1InPkcs8(byte[] pkcs1Der)
    {
        byte[] rsaEncryptionOid = [0x2A, 0x86, 0x48, 0x86, 0xF7, 0x0D, 0x01, 0x01, 0x01];
        var algorithmIdentifier = EncodeSequence(EncodeOid(rsaEncryptionOid), [0x05, 0x00]);
        return EncodeSequence(
            EncodeInteger([0x00]),
            algorithmIdentifier,
            EncodeOctetString(pkcs1Der));
    }

    private static byte[] EncryptPkcs8Pbes2(byte[] pkcs8Der, string passphrase)
    {
        const int iterations = 100_000;
        var salt = new byte[16];
        var iv = new byte[16];
        using (var rng = RandomNumberGenerator.Create())
        {
            rng.GetBytes(salt);
            rng.GetBytes(iv);
        }

        byte[] key;
        using (var kdf = new Rfc2898DeriveBytes(passphrase, salt, iterations, HashAlgorithmName.SHA256))
        {
            key = kdf.GetBytes(32);
        }

        byte[] cipherText;
        using (var aes = Aes.Create())
        {
            aes.KeySize = 256;
            aes.Padding = PaddingMode.PKCS7;
            aes.Key = key;
            aes.IV = iv;
            using var encryptor = aes.CreateEncryptor();
            cipherText = encryptor.TransformFinalBlock(pkcs8Der, 0, pkcs8Der.Length);
        }

        byte[] pbes2Oid = [0x2A, 0x86, 0x48, 0x86, 0xF7, 0x0D, 0x01, 0x05, 0x0D];
        byte[] pbkdf2Oid = [0x2A, 0x86, 0x48, 0x86, 0xF7, 0x0D, 0x01, 0x05, 0x0C];
        byte[] hmacSha256Oid = [0x2A, 0x86, 0x48, 0x86, 0xF7, 0x0D, 0x02, 0x09];
        byte[] aes256CbcOid = [0x60, 0x86, 0x48, 0x01, 0x65, 0x03, 0x04, 0x01, 0x2A];

        var prf = EncodeSequence(EncodeOid(hmacSha256Oid), [0x05, 0x00]);
        var pbkdf2Params = EncodeSequence(
            EncodeOctetString(salt),
            EncodePositiveInteger([0x01, 0x86, 0xA0]),
            prf);
        var keyDerivationFunc = EncodeSequence(EncodeOid(pbkdf2Oid), pbkdf2Params);
        var encryptionScheme = EncodeSequence(EncodeOid(aes256CbcOid), EncodeOctetString(iv));
        var pbes2Params = EncodeSequence(keyDerivationFunc, encryptionScheme);
        var encryptionAlgorithm = EncodeSequence(EncodeOid(pbes2Oid), pbes2Params);

        return EncodeSequence(encryptionAlgorithm, EncodeOctetString(cipherText));
    }

    private static byte[] EncodeSequence(params byte[][] elements)
    {
        var totalLength = elements.Sum(e => e.Length);
        var body = new byte[totalLength];
        var offset = 0;
        foreach (var element in elements)
        {
            Buffer.BlockCopy(element, 0, body, offset, element.Length);
            offset += element.Length;
        }

        return EncodeTag(0x30, body);
    }

    private static byte[] EncodePositiveInteger(byte[] value)
    {
        if (value.Length > 0 && (value[0] & 0x80) != 0)
        {
            var prefixed = new byte[value.Length + 1];
            Buffer.BlockCopy(value, 0, prefixed, 1, value.Length);
            return EncodeInteger(prefixed);
        }

        return EncodeInteger(value);
    }

    private static byte[] EncodeInteger(byte[] value) => EncodeTag(0x02, value);

    private static byte[] EncodeOctetString(byte[] value) => EncodeTag(0x04, value);

    private static byte[] EncodeOid(byte[] value) => EncodeTag(0x06, value);

    private static byte[] EncodeTag(byte tag, byte[] content)
    {
        var lengthBytes = EncodeLength(content.Length);
        var result = new byte[1 + lengthBytes.Length + content.Length];
        result[0] = tag;
        Buffer.BlockCopy(lengthBytes, 0, result, 1, lengthBytes.Length);
        Buffer.BlockCopy(content, 0, result, 1 + lengthBytes.Length, content.Length);
        return result;
    }

    private static byte[] EncodeLength(int length)
    {
        if (length < 0x80)
        {
            return [(byte)length];
        }

        if (length <= 0xFF)
        {
            return [0x81, (byte)length];
        }

        return [0x82, (byte)(length >> 8), (byte)(length & 0xFF)];
    }

    private static string FormatPem(string label, byte[] der)
    {
        var base64 = Convert.ToBase64String(der, Base64FormattingOptions.InsertLineBreaks);
        return $"-----BEGIN {label}-----\n{base64}\n-----END {label}-----\n";
    }
#endif
}
