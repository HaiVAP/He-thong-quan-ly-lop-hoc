using System.Reflection;
using EduHub.Academics.Controllers;
using EduHub.Assignments.Controllers;
using EduHub.Communication.Controllers;
using EduHub.Identity.Controllers;
using EduHub.Materials.Controllers;
using EduHub.Statistics.Controllers;
using NetArchTest.Rules;

namespace EduHub.Tests;

public class ArchitectureTests
{
    private static readonly Assembly[] ModuleAssemblies =
    [
        typeof(ClassesController).Assembly,
        typeof(AssignmentsController).Assembly,
        typeof(AnnouncementsController).Assembly,
        typeof(UsersController).Assembly,
        typeof(MaterialsController).Assembly,
        typeof(StatisticsController).Assembly
    ];

    private static readonly string[] ModuleNamespaces =
    [
        "EduHub.Academics",
        "EduHub.Assignments",
        "EduHub.Communication",
        "EduHub.Identity",
        "EduHub.Materials",
        "EduHub.Statistics"
    ];

    [Fact]
    public void Modules_do_not_depend_on_each_other()
    {
        foreach (var moduleNamespace in ModuleNamespaces)
        {
            var forbidden = ModuleNamespaces.Where(x => x != moduleNamespace).ToArray();
            var result = Types.InAssemblies(ModuleAssemblies)
                .That().ResideInNamespaceStartingWith(moduleNamespace)
                .Should().NotHaveDependencyOnAny(forbidden)
                .GetResult();

            Assert.True(result.IsSuccessful,
                $"{moduleNamespace} phụ thuộc module khác: {string.Join(", ", result.FailingTypeNames ?? [])}");
        }
    }

    [Fact]
    public void Modules_reference_only_shared_and_contracts()
    {
        foreach (var assembly in ModuleAssemblies)
        {
            var eduhubReferences = assembly.GetReferencedAssemblies()
                .Select(x => x.Name)
                .Where(name => name is not null && name.StartsWith("EduHub.", StringComparison.Ordinal))
                .OrderBy(name => name)
                .ToArray();

            Assert.Equal(["EduHub.Contracts", "EduHub.Shared"], eduhubReferences);
        }
    }

    [Fact]
    public void Modules_do_not_depend_on_the_api_host()
    {
        var result = Types.InAssemblies(ModuleAssemblies)
            .Should().NotHaveDependencyOn("EduHub.Api")
            .GetResult();

        Assert.True(result.IsSuccessful, string.Join(Environment.NewLine, result.FailingTypeNames ?? []));
    }

    [Fact]
    public void Controllers_do_not_depend_on_DbContext()
    {
        var result = Types.InAssemblies(ModuleAssemblies)
            .That().ResideInNamespaceEndingWith(".Controllers")
            .Should().NotHaveDependencyOnAny(
                "Microsoft.EntityFrameworkCore",
                "EduHub.Academics.Infrastructure",
                "EduHub.Assignments.Infrastructure",
                "EduHub.Communication.Infrastructure",
                "EduHub.Identity.Infrastructure",
                "EduHub.Materials.Infrastructure")
            .GetResult();

        Assert.True(result.IsSuccessful, string.Join(Environment.NewLine, result.FailingTypeNames ?? []));
    }
}
