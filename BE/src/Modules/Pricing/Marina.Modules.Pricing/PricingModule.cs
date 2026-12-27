using Marina.Application.Abstractions;
using Marina.Modules.Pricing.Application;
using Marina.Modules.Pricing.Application.CommissionRules;
using Marina.Modules.Pricing.Application.DiscountPrograms;
using Marina.Modules.Pricing.Application.Durations;
using Marina.Modules.Pricing.Application.PriceListItems;
using Marina.Modules.Pricing.Application.RevenueShareRules;
using Marina.Modules.Pricing.Application.ServiceCategories;
using Marina.Modules.Pricing.Application.ServiceItemPrices;
using Marina.Modules.Pricing.Application.ServiceItems;
using Marina.Modules.Pricing.Contracts;
using Marina.Modules.Pricing.Endpoints;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Marina.Modules.Pricing;

public static class PricingModule
{
    public static IServiceCollection AddPricingModule(this IServiceCollection services)
    {
        // Durations
        services.AddScoped<IQueryHandler<GetDurationsQuery, IReadOnlyList<DurationDto>>, GetDurationsHandler>();
        services.AddScoped<IQueryHandler<GetDurationByIdQuery, DurationDto>, GetDurationByIdHandler>();
        services.AddScoped<ICommandHandler<CreateDurationCommand, DurationDto>, CreateDurationHandler>();
        services.AddScoped<ICommandHandler<UpdateDurationCommand, DurationDto>, UpdateDurationHandler>();

        // Service categories
        services.AddScoped<IQueryHandler<GetServiceCategoriesQuery, IReadOnlyList<ServiceCategoryDto>>, GetServiceCategoriesHandler>();
        services.AddScoped<IQueryHandler<GetServiceCategoryByIdQuery, ServiceCategoryDto>, GetServiceCategoryByIdHandler>();
        services.AddScoped<ICommandHandler<CreateServiceCategoryCommand, ServiceCategoryDto>, CreateServiceCategoryHandler>();
        services.AddScoped<ICommandHandler<UpdateServiceCategoryCommand, ServiceCategoryDto>, UpdateServiceCategoryHandler>();

        // Service items
        services.AddScoped<IQueryHandler<GetServiceItemsQuery, ServiceItemPageDto>, GetServiceItemsHandler>();
        services.AddScoped<IQueryHandler<GetServiceItemByIdQuery, ServiceItemDto>, GetServiceItemByIdHandler>();
        services.AddScoped<ICommandHandler<CreateServiceItemCommand, ServiceItemDto>, CreateServiceItemHandler>();
        services.AddScoped<ICommandHandler<UpdateServiceItemCommand, ServiceItemDto>, UpdateServiceItemHandler>();

        // Service item prices
        services.AddScoped<IQueryHandler<GetServiceItemPricesQuery, ServiceItemPricePageDto>, GetServiceItemPricesHandler>();
        services.AddScoped<IQueryHandler<GetServiceItemPriceByIdQuery, ServiceItemPriceDto>, GetServiceItemPriceByIdHandler>();
        services.AddScoped<ICommandHandler<CreateServiceItemPriceCommand, ServiceItemPriceDto>, CreateServiceItemPriceHandler>();
        services.AddScoped<ICommandHandler<UpdateServiceItemPriceCommand, ServiceItemPriceDto>, UpdateServiceItemPriceHandler>();

        // Price list items
        services.AddScoped<IQueryHandler<GetPriceListItemsQuery, PriceListItemPageDto>, GetPriceListItemsHandler>();
        services.AddScoped<IQueryHandler<GetPriceListItemByIdQuery, PriceListItemDto>, GetPriceListItemByIdHandler>();
        services.AddScoped<ICommandHandler<CreatePriceListItemCommand, PriceListItemDto>, CreatePriceListItemHandler>();
        services.AddScoped<ICommandHandler<UpdatePriceListItemCommand, PriceListItemDto>, UpdatePriceListItemHandler>();

        // Commission rules
        services.AddScoped<IQueryHandler<GetCommissionRulesQuery, CommissionRulePageDto>, GetCommissionRulesHandler>();
        services.AddScoped<IQueryHandler<GetCommissionRuleByIdQuery, CommissionRuleDto>, GetCommissionRuleByIdHandler>();
        services.AddScoped<ICommandHandler<CreateCommissionRuleCommand, CommissionRuleDto>, CreateCommissionRuleHandler>();
        services.AddScoped<ICommandHandler<UpdateCommissionRuleCommand, CommissionRuleDto>, UpdateCommissionRuleHandler>();

        // Revenue share rules
        services.AddScoped<IQueryHandler<GetRevenueShareRulesQuery, RevenueShareRulePageDto>, GetRevenueShareRulesHandler>();
        services.AddScoped<IQueryHandler<GetRevenueShareRuleByIdQuery, RevenueShareRuleDto>, GetRevenueShareRuleByIdHandler>();
        services.AddScoped<ICommandHandler<CreateRevenueShareRuleCommand, RevenueShareRuleDto>, CreateRevenueShareRuleHandler>();
        services.AddScoped<ICommandHandler<UpdateRevenueShareRuleCommand, RevenueShareRuleDto>, UpdateRevenueShareRuleHandler>();

        // Discount programs
        services.AddScoped<IQueryHandler<GetDiscountProgramsQuery, DiscountProgramPageDto>, GetDiscountProgramsHandler>();
        services.AddScoped<IQueryHandler<GetDiscountProgramByIdQuery, DiscountProgramDto>, GetDiscountProgramByIdHandler>();
        services.AddScoped<ICommandHandler<CreateDiscountProgramCommand, DiscountProgramDto>, CreateDiscountProgramHandler>();
        services.AddScoped<ICommandHandler<UpdateDiscountProgramCommand, DiscountProgramDto>, UpdateDiscountProgramHandler>();

        services.AddScoped<IPriceResolver, PriceResolver>();

        return services;
    }

    public static IEndpointRouteBuilder MapPricingEndpoints(this IEndpointRouteBuilder endpoints)
    {
        PricingEndpoints.MapPricingEndpoints(endpoints);
        return endpoints;
    }
}
