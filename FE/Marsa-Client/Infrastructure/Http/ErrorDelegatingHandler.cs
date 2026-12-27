using System.Net;

namespace Marsa.Client.Infrastructure.Http;

/// <summary>
/// Passthrough handler — الـ ApiClient نفسه يقرأ status code ويحوّله لـ ApiError.
/// لا يرمي exceptions عشان يفسد pipeline الـ ApiResult.
/// </summary>
internal sealed class ErrorDelegatingHandler : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken ct) =>
        base.SendAsync(request, ct);
}
