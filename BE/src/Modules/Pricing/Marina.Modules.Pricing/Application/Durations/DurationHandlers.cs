using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Pricing.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Pricing.Application.Durations;

public sealed record GetDurationsQuery(bool? IsActive = null) : IQuery<IReadOnlyList<DurationDto>>;

public sealed record GetDurationByIdQuery(int Id) : IQuery<DurationDto>;

public sealed record CreateDurationCommand(int ActorUserId, CreateDurationRequest Request) : ICommand<DurationDto>;

public sealed record UpdateDurationCommand(int ActorUserId, int DurationId, UpdateDurationRequest Request) : ICommand<DurationDto>;

internal sealed class DurationRow
{
    public int Id { get; set; }
    public int Minutes { get; set; }
    public string NameAr { get; set; } = string.Empty;
    public bool IsActive { get; set; }
}

internal static class DurationData
{
    public static DurationDto Map(DurationRow row) =>
        new(row.Id, row.Minutes, row.NameAr, row.IsActive);

    public static Result<(int Minutes, string NameAr)> Validate(int minutes, string? nameAr)
    {
        if (minutes <= 0)
        {
            return Result<(int, string)>.Failure(PricingData.Validation("عدد الدقائق لازم يكون أكبر من صفر."));
        }

        var normalizedNameAr = (nameAr ?? string.Empty).Trim();
        if (normalizedNameAr.Length is 0 or > 50)
        {
            return Result<(int, string)>.Failure(PricingData.Validation("اسم المدة مطلوب (حتى 50 حرفًا)."));
        }

        return Result<(int, string)>.Success((minutes, normalizedNameAr));
    }

    public static async Task<DurationDto?> LoadAsync(
        System.Data.Common.DbConnection connection,
        System.Data.Common.DbTransaction? transaction,
        int id,
        CancellationToken ct)
    {
        var row = await connection.QuerySingleOrDefaultAsync<DurationRow>(new CommandDefinition(
            "SELECT Id, Minutes, NameAr, IsActive FROM pricing.Durations WHERE Id = @Id",
            new { Id = id },
            transaction,
            cancellationToken: ct));
        return row is null ? null : Map(row);
    }
}

internal sealed class GetDurationsHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetDurationsQuery, IReadOnlyList<DurationDto>>
{
    public async Task<Result<IReadOnlyList<DurationDto>>> Handle(GetDurationsQuery query, CancellationToken ct)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);

        var whereSql = string.Empty;
        var parameters = new DynamicParameters();
        if (query.IsActive is { } isActive)
        {
            whereSql = " WHERE IsActive = @IsActive";
            parameters.Add("IsActive", isActive);
        }

        var rows = (await connection.QueryAsync<DurationRow>(new CommandDefinition(
            "SELECT Id, Minutes, NameAr, IsActive FROM pricing.Durations" + whereSql + " ORDER BY Id",
            parameters,
            cancellationToken: ct))).AsList();

        var items = rows.Select(DurationData.Map).ToList();
        return Result<IReadOnlyList<DurationDto>>.Success(items);
    }
}

internal sealed class GetDurationByIdHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetDurationByIdQuery, DurationDto>
{
    public async Task<Result<DurationDto>> Handle(GetDurationByIdQuery query, CancellationToken ct)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);

        var row = await connection.QuerySingleOrDefaultAsync<DurationRow>(new CommandDefinition(
            "SELECT Id, Minutes, NameAr, IsActive FROM pricing.Durations WHERE Id = @Id",
            new { Id = query.Id },
            cancellationToken: ct));
        if (row is null)
        {
            return Result<DurationDto>.Failure(PricingData.NotFound("DURATION_NOT_FOUND", "المدة غير موجودة."));
        }

        return Result<DurationDto>.Success(DurationData.Map(row));
    }
}

internal sealed class CreateDurationHandler(
    IUnitOfWork unitOfWork,
    IAuditLogWriter auditLog)
    : ICommandHandler<CreateDurationCommand, DurationDto>
{
    public async Task<Result<DurationDto>> Handle(CreateDurationCommand command, CancellationToken ct)
    {
        var validation = DurationData.Validate(command.Request.Minutes, command.Request.NameAr);
        if (validation.IsFailure)
        {
            return Result<DurationDto>.Failure(validation.Error);
        }

        var (minutes, nameAr) = validation.Value;
        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var taken = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM pricing.Durations WHERE Minutes = @Minutes",
            new { Minutes = minutes },
            transaction,
            cancellationToken: ct));
        if (taken > 0)
        {
            return Result<DurationDto>.Failure(PricingData.Conflict(
                "DURATION_MINUTES_TAKEN", $"عدد دقائق ({minutes}) مستخدم مسبقًا."));
        }

        var id = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "INSERT INTO pricing.Durations (Minutes, NameAr, IsActive) VALUES (@Minutes, @NameAr, 1) OUTPUT INSERTED.Id",
            new { Minutes = minutes, NameAr = nameAr },
            transaction,
            cancellationToken: ct));

        await auditLog.WriteAsync(
            command.ActorUserId,
            AuditActions.Create,
            "Duration",
            id.ToString(System.Globalization.CultureInfo.InvariantCulture),
            $"إنشاء مدة: {minutes} دقيقة — {nameAr}",
            ct);

        var created = await DurationData.LoadAsync(connection, transaction, id, ct)
            ?? throw new InvalidOperationException("The created duration could not be reloaded.");
        return Result<DurationDto>.Success(created);
    }
}

internal sealed class UpdateDurationHandler(
    IUnitOfWork unitOfWork,
    IAuditLogWriter auditLog)
    : ICommandHandler<UpdateDurationCommand, DurationDto>
{
    public async Task<Result<DurationDto>> Handle(UpdateDurationCommand command, CancellationToken ct)
    {
        var validation = DurationData.Validate(command.Request.Minutes, command.Request.NameAr);
        if (validation.IsFailure)
        {
            return Result<DurationDto>.Failure(validation.Error);
        }

        var (minutes, nameAr) = validation.Value;
        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var row = await connection.QuerySingleOrDefaultAsync<DurationRow>(new CommandDefinition(
            "SELECT Id, Minutes, NameAr, IsActive FROM pricing.Durations WHERE Id = @Id",
            new { Id = command.DurationId },
            transaction,
            cancellationToken: ct));
        if (row is null)
        {
            return Result<DurationDto>.Failure(PricingData.NotFound("DURATION_NOT_FOUND", "المدة غير موجودة."));
        }

        var taken = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM pricing.Durations WHERE Minutes = @Minutes AND Id <> @Id",
            new { Minutes = minutes, Id = command.DurationId },
            transaction,
            cancellationToken: ct));
        if (taken > 0)
        {
            return Result<DurationDto>.Failure(PricingData.Conflict(
                "DURATION_MINUTES_TAKEN", $"عدد دقائق ({minutes}) مستخدم مسبقًا."));
        }

        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE pricing.Durations SET Minutes = @Minutes, NameAr = @NameAr WHERE Id = @Id",
            new { Id = command.DurationId, Minutes = minutes, NameAr = nameAr },
            transaction,
            cancellationToken: ct));

        await auditLog.WriteAsync(
            command.ActorUserId,
            AuditActions.Update,
            "Duration",
            command.DurationId.ToString(System.Globalization.CultureInfo.InvariantCulture),
            $"تعديل مدة: {minutes} دقيقة — {nameAr}",
            ct);

        var updated = await DurationData.LoadAsync(connection, transaction, command.DurationId, ct)
            ?? throw new InvalidOperationException("The updated duration could not be reloaded.");
        return Result<DurationDto>.Success(updated);
    }
}
