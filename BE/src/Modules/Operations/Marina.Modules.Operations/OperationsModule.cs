using Marina.Application.Abstractions;
using Marina.Modules.Finance.Contracts;
using Marina.Modules.Operations.Application.Bookings;
using Marina.Modules.Operations.Application.MooringContracts;
using Marina.Modules.Operations.Application.Rentals;
using Marina.Modules.Operations.Application.Tickets;
using Marina.Modules.Operations.Contracts;
using Marina.Modules.Operations.Endpoints;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Marina.Modules.Operations;

public static class OperationsModule
{
    public static IServiceCollection AddOperationsModule(this IServiceCollection services)
    {
        // Tickets
        services.AddScoped<IQueryHandler<GetTicketsQuery, TicketPageDto>, GetTicketsHandler>();
        services.AddScoped<IQueryHandler<GetTicketByIdQuery, TicketDto>, GetTicketByIdHandler>();
        services.AddScoped<ICommandHandler<CreateTicketCommand, TicketDto>, CreateTicketHandler>();
        services.AddScoped<ICommandHandler<StartTicketCommand, TicketDto>, StartTicketHandler>();
        services.AddScoped<ICommandHandler<CompleteTicketCommand, TicketDto>, CompleteTicketHandler>();
        services.AddScoped<ICommandHandler<CancelTicketCommand, TicketDto>, CancelTicketHandler>();

        // Bookings
        services.AddScoped<IQueryHandler<GetBookingSourcesQuery, IReadOnlyList<BookingSourceDto>>, GetBookingSourcesHandler>();
        services.AddScoped<IQueryHandler<GetBookingsQuery, BookingPageDto>, GetBookingsHandler>();
        services.AddScoped<IQueryHandler<GetBookingByIdQuery, BookingDto>, GetBookingByIdHandler>();
        services.AddScoped<ICommandHandler<CreateBookingCommand, BookingDto>, CreateBookingHandler>();
        services.AddScoped<ICommandHandler<ConfirmBookingCommand, BookingDto>, ConfirmBookingHandler>();
        services.AddScoped<ICommandHandler<CancelBookingCommand, BookingDto>, CancelBookingHandler>();
        services.AddScoped<ICommandHandler<CheckInBookingCommand, TicketDto>, CheckInBookingHandler>();

        // Rentals
        services.AddScoped<IQueryHandler<GetRentalsQuery, RentalPageDto>, GetRentalsHandler>();
        services.AddScoped<IQueryHandler<GetRentalByIdQuery, RentalDto>, GetRentalByIdHandler>();
        services.AddScoped<ICommandHandler<CreateRentalCommand, RentalDto>, CreateRentalHandler>();
        services.AddScoped<ICommandHandler<CompleteRentalCommand, RentalDto>, CompleteRentalHandler>();
        services.AddScoped<ICommandHandler<CancelRentalCommand, RentalDto>, CancelRentalHandler>();

        // Mooring contracts
        services.AddScoped<IQueryHandler<GetMooringContractsQuery, MooringContractPageDto>, GetMooringContractsHandler>();
        services.AddScoped<IQueryHandler<GetMooringContractByIdQuery, MooringContractDto>, GetMooringContractByIdHandler>();
        services.AddScoped<ICommandHandler<CreateMooringContractCommand, MooringContractDto>, CreateMooringContractHandler>();
        services.AddScoped<ICommandHandler<GenerateMooringInvoiceCommand, IssuedInvoiceResultDto>, GenerateMooringInvoiceHandler>();
        services.AddScoped<ICommandHandler<TerminateMooringContractCommand, MooringContractDto>, TerminateMooringContractHandler>();

        return services;
    }

    public static IEndpointRouteBuilder MapOperationsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        OperationsEndpoints.MapOperationsEndpoints(endpoints);
        return endpoints;
    }
}
