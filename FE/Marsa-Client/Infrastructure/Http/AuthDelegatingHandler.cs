using Marsa.Client.Core.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using System.Net.Http.Headers;

namespace Marsa.Client.Infrastructure.Http;

/// <summary>
/// يضيف Bearer token لكل طلب.
/// يستخدم IServiceProvider بدل inject مباشر لتجنب مشكلة Scoped-in-Transient في Blazor WASM.
/// </summary>
internal sealed class AuthDelegatingHandler(IServiceProvider services) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken ct)
    {
        var tokenProvider = services.GetRequiredService<ITokenProvider>();
        var token = await tokenProvider.GetAccessTokenAsync();

        if (!string.IsNullOrEmpty(token))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        return await base.SendAsync(request, ct);
    }
}
