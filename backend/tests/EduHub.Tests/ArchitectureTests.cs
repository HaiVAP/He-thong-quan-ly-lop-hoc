using EduHub.Academics.Controllers;
using EduHub.Assignments.Controllers;
using EduHub.Communication.Controllers;
using EduHub.Identity.Controllers;
using EduHub.Materials.Controllers;
using Microsoft.EntityFrameworkCore;
using NetArchTest.Rules;

namespace EduHub.Tests;

public class ArchitectureTests
{
    [Theory]
    [InlineData("EduHub.Academics", "EduHub.Assignments")]
    [InlineData("EduHub.Academics", "EduHub.Communication")]
    [InlineData("EduHub.Academics", "EduHub.Identity")]
    [InlineData("EduHub.Academics", "EduHub.Materials")]
    [InlineData("EduHub.Assignments", "EduHub.Academics")]
    [InlineData("EduHub.Assignments", "EduHub.Communication")]
    [InlineData("EduHub.Assignments", "EduHub.Identity")]
    [InlineData("EduHub.Assignments", "EduHub.Materials")]
    [InlineData("EduHub.Communication", "EduHub.Academics")]
    [InlineData("EduHub.Communication", "EduHub.Assignments")]
    [InlineData("EduHub.Communication", "EduHub.Identity")]
    [InlineData("EduHub.Communication", "EduHub.Materials")]
    [InlineData("EduHub.Identity", "EduHub.Academics")]
    [InlineData("EduHub.Identity", "EduHub.Assignments")]
    [InlineData("EduHub.Identity", "EduHub.Communication")]
    [InlineData("EduHub.Identity", "EduHub.Materials")]
    [InlineData("EduHub.Materials", "EduHub.Academics")]
    [InlineData("EduHub.Materials", "EduHub.Assignments")]
    [InlineData("EduHub.Materials", "EduHub.Communication")]
    [InlineData("EduHub.Materials", "EduHub.Identity")]
    public void Module_does_not_depend_on_another_module(string moduleNamespace, string forbiddenNamespace)
    {
        var types = Types.InAssemblies(GetModuleAssemblies())
            .That().ResideInNamespaceStartingWith(moduleNamespace)
            .GetTypes();

        var result = Types.InAssemblies(types.Select(x => x.Assembly).Distinct().ToArray())
            .That().ResideInNamespaceStartingWith(moduleNamespace)
            .Should().NotHaveDependencyOn(forbiddenNamespace)
            .GetResult();

        Assert.True(result.IsSuccessful, string.Join(Environment.NewLine,
            result.FailingTypeNames ?? []));
    }

    [Fact]
    public void Controllers_do_not_depend_on_DbContext()
    {
        var result = Types.InAssemblies(new[]
            {
                typeof(ClassesController).Assembly,
                typeof(AssignmentsController).Assembly,
                typeof(AnnouncementsController).Assembly,
                typeof(UsersController).Assembly,
                typeof(MaterialsController).Assembly
            })
            .That().ResideInNamespaceEndingWith(".Controllers")
            .Should().NotHaveDependencyOn(typeof(DbContext).FullName!)
            .GetResult();

        Assert.True(result.IsSuccessful, string.Join(Environment.NewLine,
            result.FailingTypeNames ?? []));
    }

    private static System.Reflection.Assembly[] GetModuleAssemblies() =>
    [
        typeof(ClassesController).Assembly,
        typeof(AssignmentsController).Assembly,
        typeof(AnnouncementsController).Assembly,
        typeof(UsersController).Assembly,
        typeof(MaterialsController).Assembly
    ];
}
