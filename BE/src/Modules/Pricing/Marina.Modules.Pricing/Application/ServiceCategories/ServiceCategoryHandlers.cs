using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Pricing.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Pricing.Application.ServiceCategories;

public sealed record GetServiceCategoriesQuery : IQuery<IReadOnlyList<ServiceCategoryDto>>;

public sealed record GetServiceCategoryByIdQuery(int Id) : IQuery<ServiceCategoryDto>;

public sealed record CreateServiceCategoryCommand(int ActorUserId, CreateServiceCategoryRequest Request) : ICommand<ServiceCategoryDto>;

public sealed record UpdateServiceCategoryCommand(int ActorUserId, int ServiceCategoryId, UpdateServiceCategoryRequest Request) : ICommand<ServiceCategoryDto>;

internal sealed class ServiceCategoryRow
{
    public int Id { get; set; }
    public string NameAr { get; set; } = string.Empty;
}

internal static class ServiceCategoryData
{
    public static ServiceCategoryDto Map(ServiceCategoryRow row) =>
        new(row.Id, row.NameAr);

    public static Result<string> Validate(string? nameAr)
    {
        var normalized = (nameAr ?? string.Empty).Trim();
        if (normalized.Length is 0 or > 80)
        {
            return Result<string>.Failure(PricingData.Validation("اسم الفئة مطلوب (حتى 80 حرفًا)."));
        }

        return Result<string>.Success(normalized);
    }

    public static async Task<ServiceCategoryDto?> LoadAsync(
        System.Data.Common.DbConnection connection,
        System.Data.Common.DbTransaction? transaction,
        int id,
        CancellationToken ct)
    {
        var row = await connection.QuerySingleOrDefaultAsync<ServiceCategoryRow>(new CommandDefinition(
            "SELECT Id, NameAr FROM pricing.ServiceCategories WHERE Id = @Id",
            new { Id = id },
            transaction,
            cancellationToken: ct));
        return row is null ? null : Map(row);
    }
}

internal sealed class GetServiceCategoriesHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetServiceCategoriesQuery, IReadOnlyList<ServiceCategoryDto>>
{
    public async Task<Result<IReadOnlyList<ServiceCategoryDto>>> Handle(GetServiceCategoriesQuery query, CancellationToken ct)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        var rows = (await connection.QueryAsync<ServiceCategoryRow>(new CommandDefinition(
            "SELECT Id, NameAr FROM pricing.ServiceCategories ORDER BY Id",
            cancellationToken: ct))).AsList();
        return Result<IReadOnlyList<ServiceCategoryDto>>.Success(rows.Select(ServiceCategoryData.Map).ToList());
    }
}

internal sealed class GetServiceCategoryByIdHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetServiceCategoryByIdQuery, ServiceCategoryDto>
{
    public async Task<Result<ServiceCategoryDto>> Handle(GetServiceCategoryByIdQuery query, CancellationToken ct)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        var dto = await ServiceCategoryData.LoadAsync(connection, null, query.Id, ct);
        if (dto is null)
        {
            return Result<ServiceCategoryDto>.Failure(PricingData.NotFound("SERVICE_CATEGORY_NOT_FOUND", "فئة الخدمة غير موجودة."));
        }

        return Result<ServiceCategoryDto>.Success(dto);
    }
}

internal sealed class CreateServiceCategoryHandler(
    IUnitOfWork unitOfWork,
    IAuditLogWriter auditLog)
    : ICommandHandler<CreateServiceCategoryCommand, ServiceCategoryDto>
{
    public async Task<Result<ServiceCategoryDto>> Handle(CreateServiceCategoryCommand command, CancellationToken ct)
    {
        var validation = ServiceCategoryData.Validate(command.Request.NameAr);
        if (validation.IsFailure)
        {
            return Result<ServiceCategoryDto>.Failure(validation.Error);
        }

        var nameAr = validation.Value;
        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var id = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "INSERT INTO pricing.ServiceCategories (NameAr) VALUES (@NameAr) OUTPUT INSERTED.Id",
            new { NameAr = nameAr },
            transaction,
            cancellationToken: ct));

        await auditLog.WriteAsync(
            command.ActorUserId,
            AuditActions.Create,
            "ServiceCategory",
            id.ToString(System.Globalization.CultureInfo.InvariantCulture),
            $"إنشاء فئة خدمة: {nameAr}",
            ct);

        var created = await ServiceCategoryData.LoadAsync(connection, transaction, id, ct)
            ?? throw new InvalidOperationException("The created service category could not be reloaded.");
        return Result<ServiceCategoryDto>.Success(created);
    }
}

internal sealed class UpdateServiceCategoryHandler(
    IUnitOfWork unitOfWork,
    IAuditLogWriter auditLog)
    : ICommandHandler<UpdateServiceCategoryCommand, ServiceCategoryDto>
{
    public async Task<Result<ServiceCategoryDto>> Handle(UpdateServiceCategoryCommand command, CancellationToken ct)
    {
        var validation = ServiceCategoryData.Validate(command.Request.NameAr);
        if (validation.IsFailure)
        {
            return Result<ServiceCategoryDto>.Failure(validation.Error);
        }

        var nameAr = validation.Value;
        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var row = await connection.QuerySingleOrDefaultAsync<ServiceCategoryRow>(new CommandDefinition(
            "SELECT Id, NameAr FROM pricing.ServiceCategories WHERE Id = @Id",
            new { Id = command.ServiceCategoryId },
            transaction,
            cancellationToken: ct));
        if (row is null)
        {
            return Result<ServiceCategoryDto>.Failure(PricingData.NotFound("SERVICE_CATEGORY_NOT_FOUND", "فئة الخدمة غير موجودة."));
        }

        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE pricing.ServiceCategories SET NameAr = @NameAr WHERE Id = @Id",
            new { Id = command.ServiceCategoryId, NameAr = nameAr },
            transaction,
            cancellationToken: ct));

        await auditLog.WriteAsync(
            command.ActorUserId,
            AuditActions.Update,
            "ServiceCategory",
            command.ServiceCategoryId.ToString(System.Globalization.CultureInfo.InvariantCulture),
            $"تعديل فئة خدمة: {nameAr}",
            ct);

        var updated = await ServiceCategoryData.LoadAsync(connection, transaction, command.ServiceCategoryId, ct)
            ?? throw new InvalidOperationException("The updated service category could not be reloaded.");
        return Result<ServiceCategoryDto>.Success(updated);
    }
}
