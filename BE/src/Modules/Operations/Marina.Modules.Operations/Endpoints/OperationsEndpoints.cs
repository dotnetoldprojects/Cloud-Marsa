using System.Security.Claims;
using Marina.Application.Abstractions;
using Marina.Modules.Operations.Application.Bookings;
using Marina.Modules.Operations.Application.MooringContracts;
using Marina.Modules.Operations.Application.Rentals;
using Marina.Modules.Operations.Application.Tickets;
using Marina.Modules.Operations.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Marina.Modules.Operations.Endpoints;

internal static class OperationsEndpoints
{
    public static IEndpointRouteBuilder MapOperationsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var ticketsView = PermissionPolicies.For("tickets.view");
        var ticketsCreate = PermissionPolicies.For("tickets.create");
        var ticketsCancel = PermissionPolicies.For("tickets.cancel");
        var bookingsView = PermissionPolicies.For("bookings.view");
        var bookingsManage = PermissionPolicies.For("bookings.manage");
        var rentalsView = PermissionPolicies.For("rentals.view");
        var rentalsManage = PermissionPolicies.For("rentals.manage");
        var contractsView = PermissionPolicies.For("contracts.view");
        var contractsManage = PermissionPolicies.For("contracts.manage");

        MapTickets(endpoints, ticketsView, ticketsCreate, ticketsCancel);
        MapBookings(endpoints, bookingsView, bookingsManage);
        MapRentals(endpoints, rentalsView, rentalsManage);
        MapMooringContracts(endpoints, contractsView, contractsManage);

        return endpoints;
    }

    private static void MapTickets(IEndpointRouteBuilder endpoints, string viewPolicy, string createPolicy, string cancelPolicy)
    {
        var group = endpoints.MapGroup("/api/v1/tickets").WithTags("Tickets");

        group.MapGet("/", async (int? page, int? pageSize, int? assetId, int? customerId, byte? status, IDispatcher dispatcher, CancellationToken ct) =>
        {
            var result = await dispatcher.QueryAsync(new GetTicketsQuery(page, pageSize, assetId, customerId, status), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(viewPolicy).WithName("GetTickets");

        group.MapGet("/{id:int}", async (int id, IDispatcher dispatcher, CancellationToken ct) =>
        {
            var result = await dispatcher.QueryAsync(new GetTicketByIdQuery(id), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(viewPolicy).WithName("GetTicketById");

        group.MapPost("/", async (CreateTicketRequest request, ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
        {
            if (!EndpointResults.TryGetUserId(user, out var actorId)) return EndpointResults.Unauthorized();
            var result = await dispatcher.SendAsync(new CreateTicketCommand(actorId, request), ct);
            return result.IsSuccess ? Results.Created($"/api/v1/tickets/{result.Value.Id}", result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(createPolicy).WithName("CreateTicket");

        group.MapPost("/{id:int}/start", async (int id, ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
        {
            if (!EndpointResults.TryGetUserId(user, out var actorId)) return EndpointResults.Unauthorized();
            var result = await dispatcher.SendAsync(new StartTicketCommand(actorId, id), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(createPolicy).WithName("StartTicket");

        group.MapPost("/{id:int}/complete", async (int id, CompleteTicketRequest? request, ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
        {
            if (!EndpointResults.TryGetUserId(user, out var actorId)) return EndpointResults.Unauthorized();
            var result = await dispatcher.SendAsync(new CompleteTicketCommand(actorId, id, request ?? new CompleteTicketRequest(null, null)), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(createPolicy).WithName("CompleteTicket");

        group.MapPost("/{id:int}/cancel", async (int id, CancelTicketRequest request, ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
        {
            if (!EndpointResults.TryGetUserId(user, out var actorId)) return EndpointResults.Unauthorized();
            var result = await dispatcher.SendAsync(new CancelTicketCommand(actorId, id, request), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(cancelPolicy).WithName("CancelTicket");
    }

    private static void MapBookings(IEndpointRouteBuilder endpoints, string viewPolicy, string managePolicy)
    {
        endpoints.MapGet("/api/v1/booking-sources", async (IDispatcher dispatcher, CancellationToken ct) =>
        {
            var result = await dispatcher.QueryAsync(new GetBookingSourcesQuery(), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(viewPolicy).WithTags("Bookings").WithName("GetBookingSources");

        var group = endpoints.MapGroup("/api/v1/bookings").WithTags("Bookings");

        group.MapGet("/", async (int? page, int? pageSize, byte? status, int? sourceId, IDispatcher dispatcher, CancellationToken ct) =>
        {
            var result = await dispatcher.QueryAsync(new GetBookingsQuery(page, pageSize, status, sourceId), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(viewPolicy).WithName("GetBookings");

        group.MapGet("/{id:int}", async (int id, IDispatcher dispatcher, CancellationToken ct) =>
        {
            var result = await dispatcher.QueryAsync(new GetBookingByIdQuery(id), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(viewPolicy).WithName("GetBookingById");

        group.MapPost("/", async (CreateBookingRequest request, ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
        {
            if (!EndpointResults.TryGetUserId(user, out var actorId)) return EndpointResults.Unauthorized();
            var result = await dispatcher.SendAsync(new CreateBookingCommand(actorId, request), ct);
            return result.IsSuccess ? Results.Created($"/api/v1/bookings/{result.Value.Id}", result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(managePolicy).WithName("CreateBooking");

        group.MapPost("/{id:int}/confirm", async (int id, ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
        {
            if (!EndpointResults.TryGetUserId(user, out var actorId)) return EndpointResults.Unauthorized();
            var result = await dispatcher.SendAsync(new ConfirmBookingCommand(actorId, id), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(managePolicy).WithName("ConfirmBooking");

        group.MapPost("/{id:int}/cancel", async (int id, CancelBookingRequest request, ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
        {
            if (!EndpointResults.TryGetUserId(user, out var actorId)) return EndpointResults.Unauthorized();
            var result = await dispatcher.SendAsync(new CancelBookingCommand(actorId, id, request), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(managePolicy).WithName("CancelBooking");

        group.MapPost("/{id:int}/check-in", async (int id, CheckInBookingRequest request, ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
        {
            if (!EndpointResults.TryGetUserId(user, out var actorId)) return EndpointResults.Unauthorized();
            var result = await dispatcher.SendAsync(new CheckInBookingCommand(actorId, id, request), ct);
            return result.IsSuccess ? Results.Created($"/api/v1/tickets/{result.Value.Id}", result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(managePolicy).WithName("CheckInBooking");
    }

    private static void MapRentals(IEndpointRouteBuilder endpoints, string viewPolicy, string managePolicy)
    {
        var group = endpoints.MapGroup("/api/v1/rentals").WithTags("Rentals");

        group.MapGet("/", async (int? page, int? pageSize, int? assetId, int? customerId, byte? status, IDispatcher dispatcher, CancellationToken ct) =>
        {
            var result = await dispatcher.QueryAsync(new GetRentalsQuery(page, pageSize, assetId, customerId, status), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(viewPolicy).WithName("GetRentals");

        group.MapGet("/{id:int}", async (int id, IDispatcher dispatcher, CancellationToken ct) =>
        {
            var result = await dispatcher.QueryAsync(new GetRentalByIdQuery(id), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(viewPolicy).WithName("GetRentalById");

        group.MapPost("/", async (CreateRentalRequest request, ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
        {
            if (!EndpointResults.TryGetUserId(user, out var actorId)) return EndpointResults.Unauthorized();
            var result = await dispatcher.SendAsync(new CreateRentalCommand(actorId, request), ct);
            return result.IsSuccess ? Results.Created($"/api/v1/rentals/{result.Value.Id}", result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(managePolicy).WithName("CreateRental");

        group.MapPost("/{id:int}/complete", async (int id, CompleteRentalRequest? request, ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
        {
            if (!EndpointResults.TryGetUserId(user, out var actorId)) return EndpointResults.Unauthorized();
            var result = await dispatcher.SendAsync(new CompleteRentalCommand(actorId, id, request ?? new CompleteRentalRequest(null)), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(managePolicy).WithName("CompleteRental");

        group.MapPost("/{id:int}/cancel", async (int id, CancelRentalRequest? request, ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
        {
            if (!EndpointResults.TryGetUserId(user, out var actorId)) return EndpointResults.Unauthorized();
            var result = await dispatcher.SendAsync(new CancelRentalCommand(actorId, id, request ?? new CancelRentalRequest(null)), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(managePolicy).WithName("CancelRental");
    }

    private static void MapMooringContracts(IEndpointRouteBuilder endpoints, string viewPolicy, string managePolicy)
    {
        var group = endpoints.MapGroup("/api/v1/mooring-contracts").WithTags("MooringContracts");

        group.MapGet("/", async (int? page, int? pageSize, int? assetId, int? ownerId, byte? status, IDispatcher dispatcher, CancellationToken ct) =>
        {
            var result = await dispatcher.QueryAsync(new GetMooringContractsQuery(page, pageSize, assetId, ownerId, status), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(viewPolicy).WithName("GetMooringContracts");

        group.MapGet("/{id:int}", async (int id, IDispatcher dispatcher, CancellationToken ct) =>
        {
            var result = await dispatcher.QueryAsync(new GetMooringContractByIdQuery(id), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(viewPolicy).WithName("GetMooringContractById");

        group.MapPost("/", async (CreateMooringContractRequest request, ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
        {
            if (!EndpointResults.TryGetUserId(user, out var actorId)) return EndpointResults.Unauthorized();
            var result = await dispatcher.SendAsync(new CreateMooringContractCommand(actorId, request), ct);
            return result.IsSuccess ? Results.Created($"/api/v1/mooring-contracts/{result.Value.Id}", result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(managePolicy).WithName("CreateMooringContract");

        group.MapPost("/{id:int}/generate-invoice", async (int id, GenerateMooringInvoiceRequest request, ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
        {
            if (!EndpointResults.TryGetUserId(user, out var actorId)) return EndpointResults.Unauthorized();
            var result = await dispatcher.SendAsync(new GenerateMooringInvoiceCommand(actorId, id, request), ct);
            return result.IsSuccess ? Results.Created($"/api/v1/invoices/{result.Value.InvoiceId}", result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(managePolicy).WithName("GenerateMooringInvoice");

        group.MapPost("/{id:int}/terminate", async (int id, TerminateMooringContractRequest request, ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
        {
            if (!EndpointResults.TryGetUserId(user, out var actorId)) return EndpointResults.Unauthorized();
            var result = await dispatcher.SendAsync(new TerminateMooringContractCommand(actorId, id, request), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(managePolicy).WithName("TerminateMooringContract");
    }
}
