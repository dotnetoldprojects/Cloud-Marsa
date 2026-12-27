using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Pricing.Contracts;

namespace Marina.Modules.Pricing.Application;

internal sealed class PriceResolver(IDbConnectionFactory connectionFactory) : IPriceResolver
{
    public async Task<ResolvedAssetPriceDto?> ResolveAssetPriceAsync(
        int assetId,
        int assetTypeId,
        int durationId,
        DateOnly onDate,
        CancellationToken ct = default)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        var d = onDate.ToDateTime(TimeOnly.MinValue);

        return await connection.QuerySingleOrDefaultAsync<ResolvedAssetPriceDto>(new CommandDefinition(
            """
            SELECT TOP (1) Id AS PriceListItemId, Amount, OvertimeRatePerMinute
            FROM pricing.PriceListItems
            WHERE AssetTypeId = @AssetTypeId
              AND (AssetId = @AssetId OR AssetId IS NULL)
              AND DurationId = @DurationId
              AND EffectiveFrom <= @OnDate
              AND (EffectiveTo IS NULL OR EffectiveTo >= @OnDate)
            ORDER BY CASE WHEN AssetId = @AssetId THEN 0 ELSE 1 END, EffectiveFrom DESC, Id DESC
            """,
            new { AssetId = assetId, AssetTypeId = assetTypeId, DurationId = durationId, OnDate = d },
            cancellationToken: ct));
    }

    public async Task<decimal?> ResolveServiceItemPriceAsync(
        int serviceItemId,
        int? durationId,
        DateOnly onDate,
        CancellationToken ct = default)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        var d = onDate.ToDateTime(TimeOnly.MinValue);

        return await connection.QuerySingleOrDefaultAsync<decimal?>(new CommandDefinition(
            """
            SELECT TOP (1) Amount
            FROM pricing.ServiceItemPrices
            WHERE ServiceItemId = @ServiceItemId
              AND (DurationId = @DurationId OR DurationId IS NULL)
              AND EffectiveFrom <= @OnDate
              AND (EffectiveTo IS NULL OR EffectiveTo >= @OnDate)
            ORDER BY CASE WHEN DurationId = @DurationId THEN 0 ELSE 1 END, EffectiveFrom DESC, Id DESC
            """,
            new { ServiceItemId = serviceItemId, DurationId = durationId, OnDate = d },
            cancellationToken: ct));
    }

    public async Task<ResolvedCommissionRuleDto?> ResolveCommissionRuleAsync(
        byte appliesTo,
        int assetId,
        int assetTypeId,
        int durationId,
        DateOnly onDate,
        CancellationToken ct = default)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        var d = onDate.ToDateTime(TimeOnly.MinValue);

        return await connection.QuerySingleOrDefaultAsync<ResolvedCommissionRuleDto>(new CommandDefinition(
            """
            SELECT TOP (1) CalcMethod, Value
            FROM pricing.CommissionRules
            WHERE AppliesTo = @AppliesTo
              AND (AssetId = @AssetId OR AssetId IS NULL)
              AND (AssetTypeId = @AssetTypeId OR AssetTypeId IS NULL)
              AND (DurationId = @DurationId OR DurationId IS NULL)
              AND EffectiveFrom <= @OnDate
              AND (EffectiveTo IS NULL OR EffectiveTo >= @OnDate)
            ORDER BY
              CASE WHEN AssetId = @AssetId THEN 0 ELSE 1 END,
              CASE WHEN AssetTypeId = @AssetTypeId THEN 0 ELSE 1 END,
              CASE WHEN DurationId = @DurationId THEN 0 ELSE 1 END,
              EffectiveFrom DESC, Id DESC
            """,
            new { AppliesTo = appliesTo, AssetId = assetId, AssetTypeId = assetTypeId, DurationId = durationId, OnDate = d },
            cancellationToken: ct));
    }

    public async Task<decimal?> ResolveRevenueSharePercentAsync(
        int assetId,
        int assetTypeId,
        DateOnly onDate,
        CancellationToken ct = default)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        var d = onDate.ToDateTime(TimeOnly.MinValue);

        return await connection.QuerySingleOrDefaultAsync<decimal?>(new CommandDefinition(
            """
            SELECT TOP (1) MarinaSharePercent
            FROM pricing.RevenueShareRules
            WHERE (AssetId = @AssetId OR AssetId IS NULL)
              AND (AssetTypeId = @AssetTypeId OR AssetTypeId IS NULL)
              AND EffectiveFrom <= @OnDate
              AND (EffectiveTo IS NULL OR EffectiveTo >= @OnDate)
            ORDER BY
              CASE WHEN AssetId = @AssetId THEN 0 ELSE 1 END,
              CASE WHEN AssetTypeId = @AssetTypeId THEN 0 ELSE 1 END,
              EffectiveFrom DESC, Id DESC
            """,
            new { AssetId = assetId, AssetTypeId = assetTypeId, OnDate = d },
            cancellationToken: ct));
    }

    public async Task<DiscountProgramDto?> FindDiscountProgramAsync(
        int discountProgramId,
        CancellationToken ct = default)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        return await connection.QuerySingleOrDefaultAsync<DiscountProgramDto>(new CommandDefinition(
            """
            SELECT Id, NameAr, CustomerId, DepartmentId, Method, Value, ValidFrom, ValidTo, RequiredPermissionId, IsActive
            FROM pricing.DiscountPrograms
            WHERE Id = @Id
            """,
            new { Id = discountProgramId },
            cancellationToken: ct));
    }

    public async Task<DurationDto?> FindDurationAsync(
        int durationId,
        CancellationToken ct = default)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        return await connection.QuerySingleOrDefaultAsync<DurationDto>(new CommandDefinition(
            "SELECT Id, Minutes, NameAr, IsActive FROM pricing.Durations WHERE Id = @Id",
            new { Id = durationId },
            cancellationToken: ct));
    }
}
