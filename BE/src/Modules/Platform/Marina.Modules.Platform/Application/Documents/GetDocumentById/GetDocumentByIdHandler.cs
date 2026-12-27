using Marina.Application.Abstractions;
using Marina.Modules.Platform.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Platform.Application.Documents.GetDocumentById;

public sealed record GetDocumentByIdQuery(int Id) : IQuery<DocumentDto>;

internal sealed class GetDocumentByIdHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetDocumentByIdQuery, DocumentDto>
{
    public async Task<Result<DocumentDto>> Handle(GetDocumentByIdQuery query, CancellationToken ct)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        var document = await PlatformData.LoadDocumentAsync(connection, null, query.Id, ct);

        return document is null
            ? Result<DocumentDto>.Failure(new Error("DOCUMENT_NOT_FOUND", "المستند غير موجود.", ErrorType.NotFound))
            : Result<DocumentDto>.Success(document);
    }
}
