using NetArchTest.Rules;
using Shouldly;

namespace ErpMini.ArchitectureTests;

/// <summary>
/// Keeps modules independent: a module may use another module only through its Contracts,
/// and the domain stays free of infrastructure.
/// </summary>
public class ModuleBoundaryTests
{
    private static readonly System.Reflection.Assembly[] AccountingAssemblies =
    [
        typeof(ErpMini.Accounting.Domain.AccountingErrors).Assembly,
        typeof(ErpMini.Accounting.Application.AccountingApplication).Assembly,
        typeof(ErpMini.Accounting.Infrastructure.AccountingInfrastructure).Assembly,
        typeof(ErpMini.Accounting.Api.AccountingModule).Assembly,
    ];

    [Fact]
    public void Accounting_does_not_depend_on_platform_identity_internals()
    {
        var result = Types.InAssemblies(AccountingAssemblies)
            .ShouldNot().HaveDependencyOn("ErpMini.Platform.Identity")
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(string.Join(", ", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void Platform_identity_does_not_depend_on_any_module()
    {
        var result = Types.InAssembly(typeof(ErpMini.Platform.Identity.IdentityModule).Assembly)
            .ShouldNot().HaveDependencyOn("ErpMini.Accounting")
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(string.Join(", ", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void Accounting_domain_has_no_infrastructure_dependencies()
    {
        var result = Types.InAssembly(typeof(ErpMini.Accounting.Domain.AccountingErrors).Assembly)
            .ShouldNot().HaveDependencyOnAny("Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore", "ErpMini.Infrastructure")
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(string.Join(", ", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void Accounting_contracts_depend_only_on_the_shared_kernel()
    {
        var result = Types.InAssembly(typeof(ErpMini.Accounting.Contracts.IJournalPostingApi).Assembly)
            .ShouldNot().HaveDependencyOnAny("ErpMini.Accounting.Domain", "ErpMini.Accounting.Application", "ErpMini.Infrastructure",
                "Microsoft.EntityFrameworkCore")
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(string.Join(", ", result.FailingTypeNames ?? []));
    }
}
