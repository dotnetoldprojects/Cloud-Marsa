using Blazored.LocalStorage;
using Marsa.Client.Core.Abstractions;
using Marsa.Client.Features.Auth.Services;
using Marsa.Client.Features.Bookings.Services;
using Marsa.Client.Features.Customers.Services;
using Marsa.Client.Features.Fleet.Services;
using Marsa.Client.Features.Payments.Services;
using Marsa.Client.Features.Pricing.Services;
using Marsa.Client.Features.Reports.Services;
using Marsa.Client.Features.Tickets.Services;
using Marsa.Client.Features.Treasury.Services;
using Marsa.Client.Features.Users.Services;
using Marsa.Client.Infrastructure.ApiClients;
using Marsa.Client.Infrastructure.Http;
using Marsa.Client.Infrastructure.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace Marsa.Client.Infrastructure;

public static class ServiceRegistration
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        string apiBaseUrl)
    {
        services.AddBlazoredLocalStorage();

        services.AddScoped<ITokenProvider, LocalTokenProvider>();
        services.AddTransient<AuthDelegatingHandler>();
        services.AddTransient<ErrorDelegatingHandler>();

        services
            .AddHttpClient<IApiClient, ApiClient>(client =>
            {
                client.BaseAddress = new Uri(apiBaseUrl);
                client.DefaultRequestHeaders.Add("Accept", "application/json");
            })
            .AddHttpMessageHandler<ErrorDelegatingHandler>()
            .AddHttpMessageHandler<AuthDelegatingHandler>();

        services.AddScoped<AuthService>();
        services.AddScoped<TicketsService>();
        services.AddScoped<FleetService>();
        services.AddScoped<BookingsService>();
        services.AddScoped<PaymentsService>();
        services.AddScoped<CustomersService>();
        services.AddScoped<UsersService>();
        services.AddScoped<PricingService>();
        services.AddScoped<TreasuryService>();
        services.AddScoped<ReportsService>();

        return services;
    }
}
