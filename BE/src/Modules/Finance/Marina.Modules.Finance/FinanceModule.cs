using Marina.Application.Abstractions;
using Marina.Modules.Finance.Application;
using Marina.Modules.Finance.Application.CashierShifts;
using Marina.Modules.Finance.Application.Expenses;
using Marina.Modules.Finance.Application.Invoices;
using Marina.Modules.Finance.Application.Ledgers;
using Marina.Modules.Finance.Application.MoneyAccounts;
using Marina.Modules.Finance.Application.Payments;
using Marina.Modules.Finance.Application.Payouts;
using Marina.Modules.Finance.Application.Settlements;
using Marina.Modules.Finance.Contracts;
using Marina.Modules.Finance.Endpoints;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Marina.Modules.Finance;

public static class FinanceModule
{
    public static IServiceCollection AddFinanceModule(this IServiceCollection services)
    {
        services.AddScoped<IBillingService, BillingService>();

        // Invoices
        services.AddScoped<IQueryHandler<GetInvoicesQuery, InvoicePageDto>, GetInvoicesHandler>();
        services.AddScoped<IQueryHandler<GetInvoiceByIdQuery, InvoiceDto>, GetInvoiceByIdHandler>();
        services.AddScoped<ICommandHandler<CreateInvoiceCommand, InvoiceDto>, CreateInvoiceHandler>();
        services.AddScoped<ICommandHandler<VoidInvoiceCommand, InvoiceDto>, VoidInvoiceHandler>();

        // Payments
        services.AddScoped<IQueryHandler<GetPaymentMethodsQuery, IReadOnlyList<PaymentMethodDto>>, GetPaymentMethodsHandler>();
        services.AddScoped<IQueryHandler<GetPaymentsQuery, PaymentPageDto>, GetPaymentsHandler>();
        services.AddScoped<ICommandHandler<CreatePaymentCommand, PaymentDto>, CreatePaymentHandler>();
        services.AddScoped<ICommandHandler<RefundPaymentCommand, PaymentDto>, RefundPaymentHandler>();

        // Cashier shifts
        services.AddScoped<IQueryHandler<GetCashierShiftsQuery, IReadOnlyList<CashierShiftDto>>, GetCashierShiftsHandler>();
        services.AddScoped<ICommandHandler<OpenCashierShiftCommand, CashierShiftDto>, OpenCashierShiftHandler>();
        services.AddScoped<ICommandHandler<CloseCashierShiftCommand, CashierShiftDto>, CloseCashierShiftHandler>();

        // Money accounts & transactions
        services.AddScoped<IQueryHandler<GetMoneyAccountsQuery, IReadOnlyList<MoneyAccountDto>>, GetMoneyAccountsHandler>();
        services.AddScoped<ICommandHandler<CreateMoneyAccountCommand, MoneyAccountDto>, CreateMoneyAccountHandler>();
        services.AddScoped<ICommandHandler<UpdateMoneyAccountCommand, MoneyAccountDto>, UpdateMoneyAccountHandler>();
        services.AddScoped<ICommandHandler<TransferMoneyCommand, Guid>, TransferMoneyHandler>();
        services.AddScoped<IQueryHandler<GetMoneyTransactionsQuery, MoneyTransactionPageDto>, GetMoneyTransactionsHandler>();
        services.AddScoped<ICommandHandler<CreateMoneyTransactionCommand, MoneyTransactionDto>, CreateMoneyTransactionHandler>();

        // Provider settlements
        services.AddScoped<IQueryHandler<GetProviderSettlementsQuery, ProviderSettlementPageDto>, GetProviderSettlementsHandler>();
        services.AddScoped<ICommandHandler<CreateProviderSettlementCommand, ProviderSettlementDto>, CreateProviderSettlementHandler>();

        // Expense categories & expenses
        services.AddScoped<IQueryHandler<GetExpenseCategoriesQuery, IReadOnlyList<ExpenseCategoryDto>>, GetExpenseCategoriesHandler>();
        services.AddScoped<ICommandHandler<CreateExpenseCategoryCommand, ExpenseCategoryDto>, CreateExpenseCategoryHandler>();
        services.AddScoped<ICommandHandler<UpdateExpenseCategoryCommand, ExpenseCategoryDto>, UpdateExpenseCategoryHandler>();
        services.AddScoped<IQueryHandler<GetExpensesQuery, ExpensePageDto>, GetExpensesHandler>();
        services.AddScoped<IQueryHandler<GetExpenseByIdQuery, ExpenseDto>, GetExpenseByIdHandler>();
        services.AddScoped<ICommandHandler<CreateExpenseCommand, ExpenseDto>, CreateExpenseHandler>();
        services.AddScoped<ICommandHandler<ApproveExpenseCommand, ExpenseDto>, ApproveExpenseHandler>();
        services.AddScoped<ICommandHandler<VoidExpenseCommand, ExpenseDto>, VoidExpenseHandler>();
        services.AddScoped<ICommandHandler<PayExpenseCommand, int>, PayExpenseHandler>();

        // Ledgers & payouts
        services.AddScoped<IQueryHandler<GetCommissionLedgerQuery, IReadOnlyList<CommissionLedgerDto>>, GetCommissionLedgerHandler>();
        services.AddScoped<IQueryHandler<GetRevenueShareLedgerQuery, IReadOnlyList<RevenueShareLedgerDto>>, GetRevenueShareLedgerHandler>();
        services.AddScoped<IQueryHandler<GetOwnerPayoutsQuery, IReadOnlyList<OwnerPayoutDto>>, GetOwnerPayoutsHandler>();
        services.AddScoped<ICommandHandler<CreateOwnerPayoutCommand, OwnerPayoutDto>, CreateOwnerPayoutHandler>();
        services.AddScoped<IQueryHandler<GetCommissionPayoutsQuery, IReadOnlyList<CommissionPayoutDto>>, GetCommissionPayoutsHandler>();
        services.AddScoped<ICommandHandler<CreateCommissionPayoutCommand, CommissionPayoutDto>, CreateCommissionPayoutHandler>();

        return services;
    }

    public static IEndpointRouteBuilder MapFinanceEndpoints(this IEndpointRouteBuilder endpoints)
    {
        FinanceEndpoints.MapFinanceEndpoints(endpoints);
        return endpoints;
    }
}
