using EduHub.Academics.Application.DTOs;
using EduHub.Academics.Application.Services;
using EduHub.Academics.Domain;
using EduHub.Academics.Infrastructure;
using EduHub.Contracts;
using EduHub.Contracts.Events;
using EduHub.Shared.Events;
using EduHub.Shared.Exceptions;
using Microsoft.EntityFrameworkCore;
using Moq;
using Xunit;

namespace EduHub.UnitTests;

public class ClassServiceTests
{
    private static AcademicsDbContext CreateInMemoryDb()
    {
        var options = new DbContextOptionsBuilder<AcademicsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AcademicsDbContext(options);
    }

    [Fact]
    public async Task CreateAsync_ShouldGenerateUnique8CharUppercaseHexJoinCodes()
    {
        await using var db = CreateInMemoryDb();
        var dept = new Department { Id = 1, Name = "CNTT", Code = "CNTT" };
        db.Departments.Add(dept);
        await db.SaveChangesAsync();

        var userDir = new Mock<IUserDirectory>();
        var eventBus = new Mock<IEventBus>();
        var service = new ClassService(db, userDir.Object, eventBus.Object);

        var codes = new HashSet<string>();
        for (int i = 0; i < 10; i++)
        {
            var created = await service.CreateAsync(10, new CreateClassRequest($"Lớp {i}", "Mô tả", dept.Id));
            Assert.Equal(8, created.JoinCode.Length);
            Assert.Matches("^[0-9A-F]{8}$", created.JoinCode);
            Assert.True(codes.Add(created.JoinCode), $"Mã tham gia bị trùng: {created.JoinCode}");
        }
    }

    [Fact]
    public async Task JoinAsync_ValidStudent_ShouldAddMemberAndPublishStudentJoinedEvent()
    {
        await using var db = CreateInMemoryDb();
        var dept = new Department { Id = 1, Name = "CNTT", Code = "CNTT" };
        var classRoom = new ClassRoom
        {
            Id = 1,
            Name = "Kiến trúc Phần mềm",
            DepartmentId = 1,
            LecturerId = 2,
            JoinCode = "ABCD1234",
            Status = "Active"
        };
        db.Departments.Add(dept);
        db.Classes.Add(classRoom);
        await db.SaveChangesAsync();

        var userDir = new Mock<IUserDirectory>();
        var eventBus = new Mock<IEventBus>();
        var service = new ClassService(db, userDir.Object, eventBus.Object);

        var result = await service.JoinAsync(5, new JoinClassRequest("abcd1234"));

        Assert.Equal(1, result.Id);
        Assert.Equal("Kiến trúc Phần mềm", result.Name);
        Assert.True(await db.ClassMembers.AnyAsync(m => m.ClassRoomId == 1 && m.StudentId == 5 && m.Status == "Active"));

        eventBus.Verify(
            b => b.PublishAsync(
                It.Is<StudentJoinedClassEvent>(e => e.ClassRoomId == 1 && e.StudentId == 5 && e.LecturerId == 2),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task JoinAsync_AlreadyMember_ShouldThrowConflictException()
    {
        await using var db = CreateInMemoryDb();
        db.Classes.Add(new ClassRoom
        {
            Id = 1,
            Name = "Lớp 1",
            DepartmentId = 1,
            LecturerId = 2,
            JoinCode = "JOIN0001",
            Status = "Active"
        });
        db.ClassMembers.Add(new ClassMember
        {
            ClassRoomId = 1,
            StudentId = 5,
            Status = "Active"
        });
        await db.SaveChangesAsync();

        var service = new ClassService(db, Mock.Of<IUserDirectory>(), Mock.Of<IEventBus>());

        await Assert.ThrowsAsync<ConflictException>(() =>
            service.JoinAsync(5, new JoinClassRequest("JOIN0001")));
    }

    [Fact]
    public async Task JoinAsync_ArchivedClass_ShouldThrowNotFoundException()
    {
        await using var db = CreateInMemoryDb();
        db.Classes.Add(new ClassRoom
        {
            Id = 1,
            Name = "Lớp đã đóng",
            DepartmentId = 1,
            LecturerId = 2,
            JoinCode = "ARCHIVED",
            Status = "Archived"
        });
        await db.SaveChangesAsync();

        var service = new ClassService(db, Mock.Of<IUserDirectory>(), Mock.Of<IEventBus>());

        await Assert.ThrowsAsync<NotFoundException>(() =>
            service.JoinAsync(5, new JoinClassRequest("ARCHIVED")));
    }
}

