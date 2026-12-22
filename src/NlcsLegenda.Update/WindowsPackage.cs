using System.ComponentModel;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Msi = NlcsLegenda.Update.WindowsInstaller;

namespace NlcsLegenda.Update;

[SupportedOSPlatform("windows")]
public static class WindowsPackage
{
    public const string UpgradeCode = "{7B2F4C9A-3E51-4A6D-9C2B-1F0E8D7A6C55}";
    private const string CertificateHash = "E2B9FBE20EB6E4423BA7DC723116CD77584DE3224ADB0DD8E48EF8089ACC826B";

    public static void VerifySignature(string path)
    {
        var status = Msi.GetSignature(path, Msi.InvalidHashIsFatal, out var context, IntPtr.Zero, IntPtr.Zero);
        try
        {
            if (status != 0 || context == IntPtr.Zero) throw new CryptographicException($"De bestandshandtekening is niet geldig (0x{status:X8}).");
            using var certificate = new X509Certificate2(context);
            if (!Convert.ToHexString(SHA256.HashData(certificate.RawData)).Equals(CertificateHash, StringComparison.Ordinal))
                throw new CryptographicException("Het bestand is niet ondertekend door de verwachte uitgever.");
            var now = DateTime.UtcNow;
            if (now < certificate.NotBefore.ToUniversalTime() || now > certificate.NotAfter.ToUniversalTime())
                throw new CryptographicException("Het uitgeverscertificaat is niet meer geldig. Gebruik de handmatige update-instructies.");
            if (!certificate.Extensions.OfType<X509EnhancedKeyUsageExtension>().Any(e => e.EnhancedKeyUsages.Cast<Oid>().Any(o => o.Value == "1.3.6.1.5.5.7.3.3")))
                throw new CryptographicException("Het certificaat is niet bestemd voor softwareondertekening.");
        }
        finally { if (context != IntPtr.Zero) Msi.FreeCertificate(context); }
    }

    public static Dictionary<string, string> ReadProperties(string path)
    {
        Check(Msi.OpenDatabase(path, IntPtr.Zero, out var database));
        try
        {
            Check(Msi.OpenView(database, "SELECT `Property`, `Value` FROM `Property`", out var view));
            try
            {
                Check(Msi.Execute(view, 0));
                var result = new Dictionary<string, string>(StringComparer.Ordinal);
                while (true)
                {
                    var status = Msi.Fetch(view, out var record);
                    if (status == Msi.NoMoreItems) break;
                    Check(status);
                    try { result.Add(ReadString(record, 1), ReadString(record, 2)); }
                    finally { Msi.Close(record); }
                }
                return result;
            }
            finally { Msi.Close(view); }
        }
        finally { Msi.Close(database); }
    }

    public static void VerifyInstaller(string path, ReleaseVersion expected, int? acadYear = null)
    {
        VerifySignature(path);
        var properties = ReadProperties(path);
        if (acadYear is { } year) ReleasePolicy.RequireSignedSupport(properties, year);
        if (!properties.TryGetValue("UpgradeCode", out var code) || !code.Equals(UpgradeCode, StringComparison.OrdinalIgnoreCase) ||
            !properties.TryGetValue("ProductVersion", out var version) || version != expected.ToString() ||
            !properties.TryGetValue("ProductName", out var name) || name != "NLCS Legenda" ||
            properties.TryGetValue("ALLUSERS", out var scope) && scope.Length > 0)
            throw new InvalidDataException("Deze installer hoort niet bij de gekozen NLCS Legenda-update.");
    }

    public static string? InstalledVersion()
    {
        string? installed = null;
        Span<char> product = stackalloc char[39];
        Span<char> version = stackalloc char[256];
        for (uint index = 0; ; index++)
        {
            var status = Msi.RelatedProduct(UpgradeCode, 0, index, product);
            if (status == Msi.NoMoreItems) break;
            Check(status);

            var productCode = product[..product.IndexOf('\0')].ToString();
            uint size = (uint)version.Length;
            status = Msi.ProductInfo(productCode, null, Msi.CurrentUserUnmanaged, "VersionString", version, ref size);
            if (status is Msi.UnknownProduct or Msi.UnknownProperty) continue;
            Check(status);
            if (installed is not null)
                throw new InvalidDataException("Er staan meerdere NLCS Legenda-installaties geregistreerd. Gebruik de handmatige installer.");
            installed = version[..(int)size].ToString();
        }
        return installed;
    }

    private static string ReadString(uint record, uint field)
    {
        Span<char> buffer = stackalloc char[256];
        uint size = (uint)buffer.Length;
        var status = Msi.ReadField(record, field, buffer, ref size);
        if (status == Msi.MoreData)
        {
            // de gemelde lengte is exclusief de afsluitende nul
            buffer = new char[checked((int)size + 1)];
            size = (uint)buffer.Length;
            status = Msi.ReadField(record, field, buffer, ref size);
        }
        Check(status);
        return buffer[..(int)size].ToString();
    }

    private static void Check(uint status)
    {
        if (status != 0) throw new Win32Exception((int)status);
    }
}
