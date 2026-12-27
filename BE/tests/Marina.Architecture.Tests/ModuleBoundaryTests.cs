using System.Reflection;
using Marina.Modules.Crm;
using Marina.Modules.Finance;
using Marina.Modules.Fleet;
using Marina.Modules.Hr;
using Marina.Modules.Identity;
using Marina.Modules.Operations;
using Marina.Modules.Platform;
using Marina.Modules.Pricing;
using Marina.Modules.Procurement;
using Marina.Modules.Reporting;
using Xunit;

namespace Marina.Architecture.Tests;

public sealed class ModuleBoundaryTests
{
    private static readonly Assembly[] ModuleAssemblies =
    [
        typeof(IdentityModule).Assembly,
        typeof(PlatformModule).Assembly,
        typeof(HrModule).Assembly,
        typeof(CrmModule).Assembly,
        typeof(ProcurementModule).Assembly,
        typeof(FleetModule).Assembly,
        typeof(PricingModule).Assembly,
        typeof(OperationsModule).Assembly,
        typeof(FinanceModule).Assembly,
        typeof(ReportingModule).Assembly
    ];

    [Fact]
    public void Modules_MustNotReferenceOtherModuleImplementations()
    {
        var moduleNames = ModuleAssemblies.Select(a => a.GetName().Name!).ToHashSet(StringComparer.Ordinal);

        foreach (var assembly in ModuleAssemblies)
        {
            var selfName = assembly.GetName().Name!;
            var forbidden = assembly.GetReferencedAssemblies()
                .Select(r => r.Name!)
                .Where(name => name != selfName && moduleNames.Contains(name))
                .ToList();

            Assert.Empty(forbidden);
        }
    }

    [Fact]
    public void Finance_MustNotDependOn_Operations()
    {
        var financeRefs = typeof(FinanceModule).Assembly.GetReferencedAssemblies()
            .Select(r => r.Name!)
            .ToList();

        Assert.DoesNotContain("Marina.Modules.Operations", financeRefs);
        Assert.DoesNotContain("Marina.Modules.Operations.Contracts", financeRefs);
    }

    [Fact]
    public void Contracts_MustNotReferenceModuleImplementationsOrDapper()
    {
        var moduleNames = ModuleAssemblies.Select(a => a.GetName().Name!).ToHashSet(StringComparer.Ordinal);
        var contractAssemblies = ModuleAssemblies
            .SelectMany(a => a.GetReferencedAssemblies())
            .Where(r => r.Name!.EndsWith(".Contracts", StringComparison.Ordinal))
            .DistinctBy(r => r.Name)
            .Select(Assembly.Load)
            .ToList();

        foreach (var contract in contractAssemblies)
        {
            var refs = contract.GetReferencedAssemblies().Select(r => r.Name!).ToList();
            Assert.DoesNotContain("Dapper", refs);
            Assert.All(refs, r => Assert.DoesNotContain(r, moduleNames));
        }
    }
}
