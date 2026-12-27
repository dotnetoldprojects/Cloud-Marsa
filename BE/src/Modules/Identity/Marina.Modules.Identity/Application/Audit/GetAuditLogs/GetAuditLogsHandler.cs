using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Identity.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Identity.Application.Audit.GetAuditLogs;

public sealed record GetAuditLogsQuery(
    int Page = 1,
    int PageSize = 20,
    int? UserId = null,
    byte? Action = null,
    string? EntityName = null,
    DateTime? FromUtc = null,
    DateTime? ToUtc = null) : IQuery<AuditLogPageDto>;

internal sealed class GetAuditLogsHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetAuditLogsQuery, AuditLogPageDto>
{
    public async Task<Result<AuditLogPageDto>> Handle(GetAuditLogsQuery query, CancellationToken ct)
    {
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var conditions = new List<string>();
        var parameters = new DynamicParameters();

        if (query.UserId is { } userId)
        {
            conditions.Add("a.UserId = @UserId");
            parameters.Add("UserId", userId);
        }

        if (query.Action is { } action)
        {
            conditions.Add("a.Action = @Action");
            parameters.Add("Action", action);
        }

        if (!string.IsNullOrWhiteSpace(query.EntityName))
        {
            conditions.Add("a.EntityName = @EntityName");
            parameters.Add("EntityName", query.EntityName.Trim());
        }

        if (query.FromUtc is { } fromUtc)
        {
            conditions.Add("a.OccurredAt >= @FromUtc");
            parameters.Add("FromUtc", fromUtc);
        }

        if (query.ToUtc is { } toUtc)
        {
            conditions.Add("a.OccurredAt <= @ToUtc");
            parameters.Add("ToUtc", toUtc);
        }

        var whereSql = conditions.Count == 0 ? string.Empty : "WHERE " + string.Join(" AND ", conditions);

        await using var connection = await connectionFactory.OpenAsync(ct);

        var totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            $"SELECT COUNT(1) FROM sec.AuditLog a {whereSql}",
            parameters,
            cancellationToken: ct));

        parameters.Add("Offset", (page - 1) * pageSize);
        parameters.Add("PageSize", pageSize);

        var rows = (await connection.QueryAsync<AuditLogRow>(new CommandDefinition(
            $"""
            SELECT a.Id, a.OccurredAt, a.UserId, u.UserName, a.Action, a.EntityName, a.EntityId, a.Summary, a.IpAddress
            FROM sec.AuditLog a
            LEFT JOIN sec.Users u ON u.Id = a.UserId
            {whereSql}
            ORDER BY a.Id DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY
            """,
            parameters,
            cancellationToken: ct))).AsList();

        var items = rows
            .Select(row => new AuditLogItemDto(
                row.Id,
                row.OccurredAt,
                row.UserId,
                row.UserName,
                row.Action,
                ActionNameAr(row.Action),
                row.EntityName,
                row.EntityId,
                row.Summary,
                row.IpAddress))
            .ToList();

        return Result<AuditLogPageDto>.Success(new AuditLogPageDto(items, page, pageSize, totalCount));
    }

    private static string ActionNameAr(byte action) => action switch
    {
        1 => "إنشاء",
        2 => "تعديل",
        3 => "حذف",
        4 => "إلغاء",
        5 => "اعتماد",
        6 => "تسجيل دخول",
        _ => "أخرى"
    };

    private sealed class AuditLogRow
    {
        public long Id { get; set; }

        public DateTime OccurredAt { get; set; }

        public int? UserId { get; set; }

        public string? UserName { get; set; }

        public byte Action { get; set; }

        public string EntityName { get; set; } = string.Empty;

        public string EntityId { get; set; } = string.Empty;

        public string? Summary { get; set; }

        public string? IpAddress { get; set; }
    }
}
