using System.Globalization;
using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Hr.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Hr.Application.Jobs;

public sealed record GetJobsQuery : IQuery<IReadOnlyList<JobDto>>;

public sealed record CreateJobCommand(int ActorUserId, CreateJobRequest Request) : ICommand<JobDto>;

public sealed record UpdateJobCommand(int ActorUserId, int JobId, UpdateJobRequest Request) : ICommand<JobDto>;

internal static class JobValidation
{
    public static Result<string> ValidateName(string? nameAr)
    {
        var name = nameAr?.Trim() ?? string.Empty;
        return name.Length is 0 or > 80
            ? Result<string>.Failure(new Error("VALIDATION_ERROR", "اسم الوظيفة مطلوب (حتى 80 حرفًا).", ErrorType.Validation))
            : Result<string>.Success(name);
    }
}

internal sealed class GetJobsHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetJobsQuery, IReadOnlyList<JobDto>>
{
    public async Task<Result<IReadOnlyList<JobDto>>> Handle(GetJobsQuery query, CancellationToken ct)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        var items = (await connection.QueryAsync<JobDto>(new CommandDefinition(
            "SELECT Id, NameAr FROM hr.Jobs ORDER BY Id",
            cancellationToken: ct))).AsList();

        return Result<IReadOnlyList<JobDto>>.Success(items);
    }
}

internal sealed class CreateJobHandler(IUnitOfWork unitOfWork, IAuditLogWriter auditLog)
    : ICommandHandler<CreateJobCommand, JobDto>
{
    public async Task<Result<JobDto>> Handle(CreateJobCommand command, CancellationToken ct)
    {
        var validation = JobValidation.ValidateName(command.Request.NameAr);
        if (validation.IsFailure)
        {
            return Result<JobDto>.Failure(validation.Error);
        }

        var name = validation.Value;
        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var taken = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM hr.Jobs WHERE NameAr = @NameAr",
            new { NameAr = name },
            transaction,
            cancellationToken: ct));
        if (taken > 0)
        {
            return Result<JobDto>.Failure(new Error("JOB_NAME_TAKEN", "توجد وظيفة بنفس الاسم بالفعل.", ErrorType.Conflict));
        }

        var id = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "INSERT INTO hr.Jobs (NameAr) OUTPUT INSERTED.Id VALUES (@NameAr)",
            new { NameAr = name },
            transaction,
            cancellationToken: ct));

        await auditLog.WriteAsync(
            command.ActorUserId,
            AuditActions.Create,
            "Job",
            id.ToString(CultureInfo.InvariantCulture),
            $"إنشاء وظيفة: {name}",
            ct);

        return Result<JobDto>.Success(new JobDto(id, name));
    }
}

internal sealed class UpdateJobHandler(IUnitOfWork unitOfWork, IAuditLogWriter auditLog)
    : ICommandHandler<UpdateJobCommand, JobDto>
{
    public async Task<Result<JobDto>> Handle(UpdateJobCommand command, CancellationToken ct)
    {
        var validation = JobValidation.ValidateName(command.Request.NameAr);
        if (validation.IsFailure)
        {
            return Result<JobDto>.Failure(validation.Error);
        }

        var name = validation.Value;
        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var exists = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM hr.Jobs WHERE Id = @Id",
            new { Id = command.JobId },
            transaction,
            cancellationToken: ct));
        if (exists == 0)
        {
            return Result<JobDto>.Failure(new Error("JOB_NOT_FOUND", "الوظيفة غير موجودة.", ErrorType.NotFound));
        }

        var taken = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM hr.Jobs WHERE NameAr = @NameAr AND Id <> @Id",
            new { NameAr = name, Id = command.JobId },
            transaction,
            cancellationToken: ct));
        if (taken > 0)
        {
            return Result<JobDto>.Failure(new Error("JOB_NAME_TAKEN", "توجد وظيفة بنفس الاسم بالفعل.", ErrorType.Conflict));
        }

        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE hr.Jobs SET NameAr = @NameAr WHERE Id = @Id",
            new { Id = command.JobId, NameAr = name },
            transaction,
            cancellationToken: ct));

        await auditLog.WriteAsync(
            command.ActorUserId,
            AuditActions.Update,
            "Job",
            command.JobId.ToString(CultureInfo.InvariantCulture),
            $"تعديل وظيفة: {name}",
            ct);

        return Result<JobDto>.Success(new JobDto(command.JobId, name));
    }
}
