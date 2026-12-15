using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.RegularExpressions;

// One test message only. Bind to loopback and use the trusted ASP.NET localhost certificate.
internal sealed class LocalMailbox : IDisposable
{
    private readonly TcpListener listener = new(IPAddress.Loopback, 0);

    public LocalMailbox()
    {
        listener.Start();
        Environment.SetEnvironmentVariable("GreenLawn__PublicBaseUrl", "https://localhost");
        Environment.SetEnvironmentVariable("GreenLawn__Smtp__Host", "localhost");
        Environment.SetEnvironmentVariable("GreenLawn__Smtp__Port", ((IPEndPoint)listener.LocalEndpoint).Port.ToString());
        Environment.SetEnvironmentVariable("GreenLawn__Smtp__From", "test@example.test");
        Environment.SetEnvironmentVariable("GreenLawn__Smtp__Username", "");
    }

    public async Task<string> ReceiveResetAsync(string recipient)
    {
        using var store = new X509Store(StoreName.My, StoreLocation.CurrentUser);
        store.Open(OpenFlags.ReadOnly);
        using var certificate = store.Certificates.Find(X509FindType.FindBySubjectDistinguishedName, "CN=localhost", true)
            .Where(c => c.HasPrivateKey).OrderByDescending(c => c.NotAfter).First();
        using var client = await listener.AcceptTcpClientAsync();
        var stream = client.GetStream();
        using var reader = new StreamReader(stream, Encoding.ASCII, false, 1024, true);
        using var writer = new StreamWriter(stream, Encoding.ASCII, 1024, true) { AutoFlush = true, NewLine = "\r\n" };
        await writer.WriteLineAsync("220 localhost");
        await Expect(reader, "EHLO");
        await writer.WriteLineAsync("250-localhost\r\n250 STARTTLS");
        await Expect(reader, "STARTTLS");
        await writer.WriteLineAsync("220 Begin TLS");
        using var tls = new SslStream(stream);
        await tls.AuthenticateAsServerAsync(certificate);
        using var input = new StreamReader(tls);
        using var output = new StreamWriter(tls, Encoding.ASCII) { AutoFlush = true, NewLine = "\r\n" };
        foreach (var command in new[] { "EHLO", "MAIL FROM:", $"RCPT TO:<{recipient}>" })
        {
            await Expect(input, command);
            await output.WriteLineAsync("250 OK");
        }
        await Expect(input, "DATA");
        await output.WriteLineAsync("354 Send message");
        var mail = new StringBuilder();
        while (await input.ReadLineAsync() is { } line && line != ".")
            mail.AppendLine(line);
        await output.WriteLineAsync("250 Accepted");
        var body = mail.ToString().Replace("=\r\n", "").Replace("=\n", "");
        body = Regex.Replace(body, "=([A-Fa-f0-9]{2})", m => ((char)Convert.ToByte(m.Groups[1].Value, 16)).ToString());
        var url = Regex.Match(body, @"https://localhost/account/reset-password\?\S+");
        if (!url.Success) throw new InvalidOperationException("Reset link missing from email.");
        return new Uri(url.Value).PathAndQuery;
    }

    private static async Task Expect(StreamReader reader, string command)
    {
        if ((await reader.ReadLineAsync())?.StartsWith(command, StringComparison.OrdinalIgnoreCase) != true)
            throw new InvalidOperationException($"Expected SMTP command {command}.");
    }

    public void Dispose() => listener.Stop();
}
