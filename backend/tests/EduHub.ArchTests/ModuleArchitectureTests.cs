using System.Reflection;
using EduHub.Academics;
using EduHub.Assignments;
using EduHub.Communication;
using EduHub.Identity;
using EduHub.Materials;
using EduHub.Statistics;
using Microsoft.AspNetCore.Mvc;
using NetArchTest.Rules;
using Xunit;

namespace EduHub.ArchTests;

public class ModuleArchitectureTests
{
    private static readonly Assembly[] ModuleAssemblies =
    [
        typeof(IdentityModuleExtensions).Assembly,
        typeof(AcademicsModuleExtensions).Assembly,
        typeof(AssignmentsModuleExtensions).Assembly,
        typeof(CommunicationModuleExtensions).Assembly,
        typeof(MaterialsModuleExtensions).Assembly,
        typeof(StatisticsModuleExtensions).Assembly
    ];

    private static readonly string[] ModuleNamespaces =
    [
        "EduHub.Identity",
        "EduHub.Academics",
        "EduHub.Assignments",
        "EduHub.Communication",
        "EduHub.Materials",
        "EduHub.Statistics"
    ];

    [Fact]
    public void Modules_ShouldNotDependOnOtherModules()
    {
        foreach (var assembly in ModuleAssemblies)
        {
            var currentModuleName = assembly.GetName().Name!;
            var otherModules = ModuleNamespaces.Where(ns => ns != currentModuleName).ToArray();

            var result = Types.InAssembly(assembly)
                .ShouldNot()
                .HaveDependencyOnAny(otherModules)
                .GetResult();

            Assert.True(
                result.IsSuccessful,
                $"Module {currentModuleName} vi phạm ràng buộc độc lập: phụ thuộc vào module khác ({string.Join(", ", result.FailingTypeNames ?? [])}).");
        }
    }

    [Fact]
    public void Modules_ShouldOnlyReferenceSharedAndContractsAmongEduHubAssemblies()
    {
        var allowedEduHubAssemblies = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "EduHub.Shared",
            "EduHub.Contracts"
        };

        foreach (var assembly in ModuleAssemblies)
        {
            var currentName = assembly.GetName().Name!;
            var referencedEduHubAssemblies = assembly
                .GetReferencedAssemblies()
                .Select(a => a.Name!)
                .Where(name => name.StartsWith("EduHub.", StringComparison.OrdinalIgnoreCase))
                .ToList();

            var forbidden = referencedEduHubAssemblies
                .Where(name => !allowedEduHubAssemblies.Contains(name))
                .ToList();

            Assert.True(
                forbidden.Count == 0,
                $"Module {currentName} chỉ được phép tham chiếu Shared và Contracts, nhưng đang tham chiếu: {string.Join(", ", forbidden)}.");
        }
    }

    [Fact]
    public void ModuleControllers_ShouldNotDependDirectlyOnDbContext()
    {
        foreach (var assembly in ModuleAssemblies)
        {
            var result = Types.InAssembly(assembly)
                .That()
                .Inherit(typeof(ControllerBase))
                .ShouldNot()
                .HaveDependencyOnAny(
                    "Microsoft.EntityFrameworkCore",
                    "EduHub.Identity.Infrastructure",
                    "EduHub.Academics.Infrastructure",
                    "EduHub.Assignments.Infrastructure",
                    "EduHub.Communication.Infrastructure",
                    "EduHub.Materials.Infrastructure")
                .GetResult();

            Assert.True(
                result.IsSuccessful,
                $"Controller trong {assembly.GetName().Name} đang phụ thuộc trực tiếp vào DbContext/Infrastructure: {string.Join(", ", result.FailingTypeNames ?? [])}.");
        }
    }
}

