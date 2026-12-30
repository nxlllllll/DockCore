using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.Http.Connections.Client;
using Microsoft.Extensions.Options;

namespace DockCore.Tests.Fixtures.SignalR;

/// <summary>Создаёт сертификат локального хаба и ограничивает доверие клиента этим сертификатом.</summary>
internal sealed class AgentHubCertificate : IConfigureOptions<HttpConnectionOptions>, IDisposable
{
    /// <summary>Выпускает временный сертификат для адреса обратной связи.</summary>
    public AgentHubCertificate()
    {
        using ECDsa key = ECDsa.Create(curve: ECCurve.NamedCurves.nistP256);
        CertificateRequest request = new CertificateRequest(
            subjectName: "CN=DockCore Test Hub",
            key: key,
            hashAlgorithm: HashAlgorithmName.SHA256
        );
        SubjectAlternativeNameBuilder names = new SubjectAlternativeNameBuilder();
        names.AddIpAddress(ipAddress: IPAddress.Loopback);
        request.CertificateExtensions.Add(item: names.Build());
        DateTimeOffset now = TimeProvider.System.GetUtcNow();
        using X509Certificate2 certificate = request.CreateSelfSigned(
            notBefore: now.AddMinutes(minutes: -1),
            notAfter: now.AddHours(hours: 1)
        );
        // Schannel на Windows нужен импортированный ключ для TLS-сервера.
        Certificate = X509CertificateLoader.LoadPkcs12(
            data: certificate.Export(contentType: X509ContentType.Pfx),
            password: null
        );
    }

    /// <summary>Сертификат сервера, действующий только в рамках теста.</summary>
    public X509Certificate2 Certificate { get; }

    /// <inheritdoc />
    [SuppressMessage(category: "Security", checkId: "MA0039", Justification = "Pin the ephemeral test server only.")]
    public void Configure(HttpConnectionOptions options)
    {
        options.HttpMessageHandlerFactory = handler =>
        {
            HttpClientHandler client = (HttpClientHandler)handler;
            client.ServerCertificateCustomValidationCallback = (_, certificate, _, errors) =>
                IsTrusted(certificate: certificate, errors: errors);
            return client;
        };
        options.WebSocketConfiguration = socket =>
            socket.RemoteCertificateValidationCallback = (_, certificate, _, errors) =>
                IsTrusted(certificate: certificate, errors: errors);
    }

    private bool IsTrusted(X509Certificate? certificate, SslPolicyErrors errors)
        => errors is SslPolicyErrors.None or SslPolicyErrors.RemoteCertificateChainErrors &&
            certificate is X509Certificate2 presented &&
            Certificate.RawDataMemory.Span.SequenceEqual(other: presented.RawDataMemory.Span);

    /// <inheritdoc />
    public void Dispose()
        => Certificate.Dispose();
}
