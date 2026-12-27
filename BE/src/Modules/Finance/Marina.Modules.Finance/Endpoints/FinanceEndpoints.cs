using System.Security.Claims;
using Marina.Application.Abstractions;
using Marina.Modules.Finance.Application.CashierShifts;
using Marina.Modules.Finance.Application.Expenses;
using Marina.Modules.Finance.Application.Invoices;
using Marina.Modules.Finance.Application.Ledgers;
using Marina.Modules.Finance.Application.MoneyAccounts;
using Marina.Modules.Finance.Application.Payments;
using Marina.Modules.Finance.Application.Payouts;
using Marina.Modules.Finance.Application.Settlements;
using Marina.Modules.Finance.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Marina.Modules.Finance.Endpoints;

internal static class FinanceEndpoints
{
    public static IEndpointRouteBuilder MapFinanceEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var invoicesView = PermissionPolicies.For("invoices.view");
        var invoicesCreate = PermissionPolicies.For("invoices.create");
        var invoicesVoid = PermissionPolicies.For("invoices.void");
        var paymentsView = PermissionPolicies.For("payments.view");
        var paymentsCreate = PermissionPolicies.For("payments.create");
        var paymentsRefund = PermissionPolicies.For("payments.refund");
        var expensesView = PermissionPolicies.For("expenses.view");
        var expensesManage = PermissionPolicies.For("expenses.manage");
        var accountsManage = PermissionPolicies.For("accounts.manage");
        var settlementsManage = PermissionPolicies.For("settlements.manage");
        var payoutsManage = PermissionPolicies.For("payouts.manage");

        MapInvoices(endpoints, invoicesView, invoicesCreate, invoicesVoid);
        MapPayments(endpoints, paymentsView, paymentsCreate, paymentsRefund);
        MapCashierShifts(endpoints, paymentsView, paymentsCreate);
        MapMoneyAccounts(endpoints, paymentsView, accountsManage);
        MapSettlements(endpoints, settlementsManage);
        MapExpenses(endpoints, expensesView, expensesManage);
        MapLedgersAndPayouts(endpoints, paymentsView, payoutsManage);

        return endpoints;
    }

    private static void MapInvoices(IEndpointRouteBuilder endpoints, string viewPolicy, string createPolicy, string voidPolicy)
    {
        var group = endpoints.MapGroup("/api/v1/invoices").WithTags("Invoices");

        group.MapGet("/", async (int? page, int? pageSize, int? departmentId, int? customerId, byte? status, byte? invoiceType, IDispatcher dispatcher, CancellationToken ct) =>
        {
            var result = await dispatcher.QueryAsync(new GetInvoicesQuery(page, pageSize, departmentId, customerId, status, invoiceType), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(viewPolicy).WithName("GetInvoices");

        group.MapGet("/{id:int}", async (int id, IDispatcher dispatcher, CancellationToken ct) =>
        {
            var result = await dispatcher.QueryAsync(new GetInvoiceByIdQuery(id), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(viewPolicy).WithName("GetInvoiceById");

        group.MapPost("/", async (CreateInvoiceRequest request, ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
        {
            if (!EndpointResults.TryGetUserId(user, out var actorId)) return EndpointResults.Unauthorized();
            var result = await dispatcher.SendAsync(new CreateInvoiceCommand(actorId, request), ct);
            return result.IsSuccess ? Results.Created($"/api/v1/invoices/{result.Value.Id}", result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(createPolicy).WithName("CreateInvoice");

        group.MapPost("/{id:int}/void", async (int id, VoidInvoiceRequest request, ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
        {
            if (!EndpointResults.TryGetUserId(user, out var actorId)) return EndpointResults.Unauthorized();
            var result = await dispatcher.SendAsync(new VoidInvoiceCommand(actorId, id, request), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(voidPolicy).WithName("VoidInvoice");
    }

    private static void MapPayments(IEndpointRouteBuilder endpoints, string viewPolicy, string createPolicy, string refundPolicy)
    {
        endpoints.MapGet("/api/v1/payment-methods", async (bool? isActive, IDispatcher dispatcher, CancellationToken ct) =>
        {
            var result = await dispatcher.QueryAsync(new GetPaymentMethodsQuery(isActive), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization().WithTags("PaymentMethods").WithName("GetPaymentMethods");

        var group = endpoints.MapGroup("/api/v1/payments").WithTags("Payments");

        group.MapGet("/", async (int? page, int? pageSize, int? invoiceId, int? bookingId, int? shiftId, byte? status, IDispatcher dispatcher, CancellationToken ct) =>
        {
            var result = await dispatcher.QueryAsync(new GetPaymentsQuery(page, pageSize, invoiceId, bookingId, shiftId, status), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(viewPolicy).WithName("GetPayments");

        group.MapPost("/", async (CreatePaymentRequest request, ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
        {
            if (!EndpointResults.TryGetUserId(user, out var actorId)) return EndpointResults.Unauthorized();
            var result = await dispatcher.SendAsync(new CreatePaymentCommand(actorId, request), ct);
            return result.IsSuccess ? Results.Created($"/api/v1/payments/{result.Value.Id}", result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(createPolicy).WithName("CreatePayment");

        group.MapPost("/{id:int}/refund", async (int id, RefundPaymentRequest request, ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
        {
            if (!EndpointResults.TryGetUserId(user, out var actorId)) return EndpointResults.Unauthorized();
            var result = await dispatcher.SendAsync(new RefundPaymentCommand(actorId, id, request), ct);
            return result.IsSuccess ? Results.Created($"/api/v1/payments/{result.Value.Id}", result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(refundPolicy).WithName("RefundPayment");
    }

    private static void MapCashierShifts(IEndpointRouteBuilder endpoints, string viewPolicy, string createPolicy)
    {
        var group = endpoints.MapGroup("/api/v1/cashier-shifts").WithTags("CashierShifts");

        group.MapGet("/", async (int? userId, bool? openOnly, IDispatcher dispatcher, CancellationToken ct) =>
        {
            var result = await dispatcher.QueryAsync(new GetCashierShiftsQuery(userId, openOnly), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(viewPolicy).WithName("GetCashierShifts");

        group.MapPost("/open", async (OpenCashierShiftRequest request, ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
        {
            if (!EndpointResults.TryGetUserId(user, out var actorId)) return EndpointResults.Unauthorized();
            var result = await dispatcher.SendAsync(new OpenCashierShiftCommand(actorId, request), ct);
            return result.IsSuccess ? Results.Created($"/api/v1/cashier-shifts/{result.Value.Id}", result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(createPolicy).WithName("OpenCashierShift");

        group.MapPost("/{id:int}/close", async (int id, CloseCashierShiftRequest request, ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
        {
            if (!EndpointResults.TryGetUserId(user, out var actorId)) return EndpointResults.Unauthorized();
            var result = await dispatcher.SendAsync(new CloseCashierShiftCommand(actorId, id, request), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(createPolicy).WithName("CloseCashierShift");
    }

    private static void MapMoneyAccounts(IEndpointRouteBuilder endpoints, string viewPolicy, string managePolicy)
    {
        var group = endpoints.MapGroup("/api/v1/money-accounts").WithTags("MoneyAccounts");

        group.MapGet("/", async (bool? isActive, int? departmentId, byte? accountType, IDispatcher dispatcher, CancellationToken ct) =>
        {
            var result = await dispatcher.QueryAsync(new GetMoneyAccountsQuery(isActive, departmentId, accountType), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(viewPolicy).WithName("GetMoneyAccounts");

        group.MapPost("/", async (CreateMoneyAccountRequest request, ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
        {
            if (!EndpointResults.TryGetUserId(user, out var actorId)) return EndpointResults.Unauthorized();
            var result = await dispatcher.SendAsync(new CreateMoneyAccountCommand(actorId, request), ct);
            return result.IsSuccess ? Results.Created($"/api/v1/money-accounts/{result.Value.Id}", result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(managePolicy).WithName("CreateMoneyAccount");

        group.MapPut("/{id:int}", async (int id, UpdateMoneyAccountRequest request, ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
        {
            if (!EndpointResults.TryGetUserId(user, out var actorId)) return EndpointResults.Unauthorized();
            var result = await dispatcher.SendAsync(new UpdateMoneyAccountCommand(actorId, id, request), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(managePolicy).WithName("UpdateMoneyAccount");

        group.MapPost("/transfer", async (TransferMoneyRequest request, ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
        {
            if (!EndpointResults.TryGetUserId(user, out var actorId)) return EndpointResults.Unauthorized();
            var result = await dispatcher.SendAsync(new TransferMoneyCommand(actorId, request), ct);
            return result.IsSuccess ? Results.Ok(new { transferGroupId = result.Value }) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(managePolicy).WithName("TransferMoney");

        var txGroup = endpoints.MapGroup("/api/v1/money-transactions").WithTags("MoneyTransactions");
        txGroup.MapGet("/", async (int? page, int? pageSize, int? moneyAccountId, byte? transactionType, IDispatcher dispatcher, CancellationToken ct) =>
        {
            var result = await dispatcher.QueryAsync(new GetMoneyTransactionsQuery(page, pageSize, moneyAccountId, transactionType), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(viewPolicy).WithName("GetMoneyTransactions");

        txGroup.MapPost("/", async (CreateMoneyTransactionRequest request, ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
        {
            if (!EndpointResults.TryGetUserId(user, out var actorId)) return EndpointResults.Unauthorized();
            var result = await dispatcher.SendAsync(new CreateMoneyTransactionCommand(actorId, request), ct);
            return result.IsSuccess ? Results.Created($"/api/v1/money-transactions/{result.Value.Id}", result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(managePolicy).WithName("CreateMoneyTransaction");
    }

    private static void MapSettlements(IEndpointRouteBuilder endpoints, string managePolicy)
    {
        var group = endpoints.MapGroup("/api/v1/provider-settlements").WithTags("ProviderSettlements");

        group.MapGet("/", async (int? page, int? pageSize, int? paymentMethodId, IDispatcher dispatcher, CancellationToken ct) =>
        {
            var result = await dispatcher.QueryAsync(new GetProviderSettlementsQuery(page, pageSize, paymentMethodId), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(managePolicy).WithName("GetProviderSettlements");

        group.MapPost("/", async (CreateProviderSettlementRequest request, ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
        {
            if (!EndpointResults.TryGetUserId(user, out var actorId)) return EndpointResults.Unauthorized();
            var result = await dispatcher.SendAsync(new CreateProviderSettlementCommand(actorId, request), ct);
            return result.IsSuccess ? Results.Created($"/api/v1/provider-settlements/{result.Value.Id}", result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(managePolicy).WithName("CreateProviderSettlement");
    }

    private static void MapExpenses(IEndpointRouteBuilder endpoints, string viewPolicy, string managePolicy)
    {
        var catGroup = endpoints.MapGroup("/api/v1/expense-categories").WithTags("ExpenseCategories");
        catGroup.MapGet("/", async (bool? isActive, IDispatcher dispatcher, CancellationToken ct) =>
        {
            var result = await dispatcher.QueryAsync(new GetExpenseCategoriesQuery(isActive), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(viewPolicy).WithName("GetExpenseCategories");

        catGroup.MapPost("/", async (CreateExpenseCategoryRequest request, ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
        {
            if (!EndpointResults.TryGetUserId(user, out var actorId)) return EndpointResults.Unauthorized();
            var result = await dispatcher.SendAsync(new CreateExpenseCategoryCommand(actorId, request), ct);
            return result.IsSuccess ? Results.Created($"/api/v1/expense-categories/{result.Value.Id}", result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(managePolicy).WithName("CreateExpenseCategory");

        catGroup.MapPut("/{id:int}", async (int id, UpdateExpenseCategoryRequest request, ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
        {
            if (!EndpointResults.TryGetUserId(user, out var actorId)) return EndpointResults.Unauthorized();
            var result = await dispatcher.SendAsync(new UpdateExpenseCategoryCommand(actorId, id, request), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(managePolicy).WithName("UpdateExpenseCategory");

        var group = endpoints.MapGroup("/api/v1/expenses").WithTags("Expenses");
        group.MapGet("/", async (int? page, int? pageSize, int? categoryId, int? departmentId, byte? status, IDispatcher dispatcher, CancellationToken ct) =>
        {
            var result = await dispatcher.QueryAsync(new GetExpensesQuery(page, pageSize, categoryId, departmentId, status), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(viewPolicy).WithName("GetExpenses");

        group.MapGet("/{id:int}", async (int id, IDispatcher dispatcher, CancellationToken ct) =>
        {
            var result = await dispatcher.QueryAsync(new GetExpenseByIdQuery(id), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(viewPolicy).WithName("GetExpenseById");

        group.MapPost("/", async (CreateExpenseRequest request, ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
        {
            if (!EndpointResults.TryGetUserId(user, out var actorId)) return EndpointResults.Unauthorized();
            var result = await dispatcher.SendAsync(new CreateExpenseCommand(actorId, request), ct);
            return result.IsSuccess ? Results.Created($"/api/v1/expenses/{result.Value.Id}", result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(managePolicy).WithName("CreateExpense");

        group.MapPost("/{id:int}/approve", async (int id, ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
        {
            if (!EndpointResults.TryGetUserId(user, out var actorId)) return EndpointResults.Unauthorized();
            var result = await dispatcher.SendAsync(new ApproveExpenseCommand(actorId, id), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(managePolicy).WithName("ApproveExpense");

        group.MapPost("/{id:int}/void", async (int id, ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
        {
            if (!EndpointResults.TryGetUserId(user, out var actorId)) return EndpointResults.Unauthorized();
            var result = await dispatcher.SendAsync(new VoidExpenseCommand(actorId, id), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(managePolicy).WithName("VoidExpense");

        group.MapPost("/{id:int}/pay", async (int id, PayExpenseRequest request, ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
        {
            if (!EndpointResults.TryGetUserId(user, out var actorId)) return EndpointResults.Unauthorized();
            var result = await dispatcher.SendAsync(new PayExpenseCommand(actorId, id, request), ct);
            return result.IsSuccess ? Results.Created($"/api/v1/expenses/{id}/payments/{result.Value}", new { expensePaymentId = result.Value }) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(managePolicy).WithName("PayExpense");
    }

    private static void MapLedgersAndPayouts(IEndpointRouteBuilder endpoints, string viewPolicy, string payoutsManagePolicy)
    {
        endpoints.MapGet("/api/v1/commission-ledger", async (int? userId, int? driverId, bool? unpaidOnly, IDispatcher dispatcher, CancellationToken ct) =>
        {
            var result = await dispatcher.QueryAsync(new GetCommissionLedgerQuery(userId, driverId, unpaidOnly), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(viewPolicy).WithTags("Ledgers").WithName("GetCommissionLedger");

        endpoints.MapGet("/api/v1/revenue-share-ledger", async (int? ownerId, bool? unpaidOnly, IDispatcher dispatcher, CancellationToken ct) =>
        {
            var result = await dispatcher.QueryAsync(new GetRevenueShareLedgerQuery(ownerId, unpaidOnly), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(viewPolicy).WithTags("Ledgers").WithName("GetRevenueShareLedger");

        var ownerGroup = endpoints.MapGroup("/api/v1/owner-payouts").WithTags("Payouts");
        ownerGroup.MapGet("/", async (int? ownerId, IDispatcher dispatcher, CancellationToken ct) =>
        {
            var result = await dispatcher.QueryAsync(new GetOwnerPayoutsQuery(ownerId), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(payoutsManagePolicy).WithName("GetOwnerPayouts");

        ownerGroup.MapPost("/", async (CreateOwnerPayoutRequest request, ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
        {
            if (!EndpointResults.TryGetUserId(user, out var actorId)) return EndpointResults.Unauthorized();
            var result = await dispatcher.SendAsync(new CreateOwnerPayoutCommand(actorId, request), ct);
            return result.IsSuccess ? Results.Created($"/api/v1/owner-payouts/{result.Value.Id}", result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(payoutsManagePolicy).WithName("CreateOwnerPayout");

        var commGroup = endpoints.MapGroup("/api/v1/commission-payouts").WithTags("Payouts");
        commGroup.MapGet("/", async (byte? recipientKind, int? userId, int? driverId, IDispatcher dispatcher, CancellationToken ct) =>
        {
            var result = await dispatcher.QueryAsync(new GetCommissionPayoutsQuery(recipientKind, userId, driverId), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(payoutsManagePolicy).WithName("GetCommissionPayouts");

        commGroup.MapPost("/", async (CreateCommissionPayoutRequest request, ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
        {
            if (!EndpointResults.TryGetUserId(user, out var actorId)) return EndpointResults.Unauthorized();
            var result = await dispatcher.SendAsync(new CreateCommissionPayoutCommand(actorId, request), ct);
            return result.IsSuccess ? Results.Created($"/api/v1/commission-payouts/{result.Value.Id}", result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(payoutsManagePolicy).WithName("CreateCommissionPayout");
    }
}
