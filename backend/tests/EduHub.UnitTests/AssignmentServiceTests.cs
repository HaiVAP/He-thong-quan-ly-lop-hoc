using EduHub.Assignments.Application.DTOs;
using EduHub.Assignments.Application.Services;
using EduHub.Assignments.Domain;
using EduHub.Assignments.Infrastructure;
using EduHub.Contracts;
using EduHub.Contracts.Events;
using EduHub.Shared.Events;
using EduHub.Shared.Exceptions;
using Microsoft.EntityFrameworkCore;
using Moq;
using Xunit;

namespace EduHub.UnitTests;

public class AssignmentServiceTests
{
    private static AssignmentsDbContext CreateInMemoryDb()
    {
        var options = new DbContextOptionsBuilder<AssignmentsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AssignmentsDbContext(options);
    }

    private static AssignmentService CreateService(
        AssignmentsDbContext db,
        Mock<IClassAccess>? classAccess = null,
        Mock<IEventBus>? eventBus = null)
    {
        return new AssignmentService(
            db,
            (classAccess ?? new Mock<IClassAccess>()).Object,
            Mock.Of<IUserDirectory>(),
            Mock.Of<IStorageService>(),
            (eventBus ?? new Mock<IEventBus>()).Object);
    }

    [Fact]
    public async Task SubmitAsync_NotClassMember_ShouldThrowForbiddenException()
    {
        await using var db = CreateInMemoryDb();
        db.Assignments.Add(new Assignment
        {
            Id = 1,
            ClassRoomId = 10,
            CreatedById = 2,
            Title = "BT1",
            Deadline = DateTime.UtcNow.AddDays(3),
            AllowResubmit = true,
            MaxAttempts = 2
        });
        await db.SaveChangesAsync();

        var classAccess = new Mock<IClassAccess>();
        classAccess.Setup(x => x.IsMemberOfClassAsync(10, 99, It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var service = CreateService(db, classAccess);

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.SubmitAsync(1, 99, new SubmitAssignmentRequest("Nội dung", null)));
    }

    [Fact]
    public async Task SubmitAsync_PastDeadline_ShouldThrowBadRequestException()
    {
        await using var db = CreateInMemoryDb();
        db.Assignments.Add(new Assignment
        {
            Id = 1,
            ClassRoomId = 10,
            CreatedById = 2,
            Title = "BT Quá hạn",
            Deadline = DateTime.UtcNow.AddHours(-1),
            AllowResubmit = true,
            MaxAttempts = 2
        });
        await db.SaveChangesAsync();

        var classAccess = new Mock<IClassAccess>();
        classAccess.Setup(x => x.IsMemberOfClassAsync(10, 5, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var service = CreateService(db, classAccess);

        await Assert.ThrowsAsync<BadRequestException>(() =>
            service.SubmitAsync(1, 5, new SubmitAssignmentRequest("Nộp muộn", null)));
    }

    [Fact]
    public async Task SubmitAsync_ResubmitDisabled_ShouldThrowConflictException()
    {
        await using var db = CreateInMemoryDb();
        db.Assignments.Add(new Assignment
        {
            Id = 1,
            ClassRoomId = 10,
            CreatedById = 2,
            Title = "BT Chỉ nộp 1 lần",
            Deadline = DateTime.UtcNow.AddDays(1),
            AllowResubmit = false,
            MaxAttempts = 3
        });
        db.Submissions.Add(new Submission
        {
            AssignmentId = 1,
            StudentId = 5,
            AttemptNumber = 1,
            Content = "Lần 1"
        });
        await db.SaveChangesAsync();

        var classAccess = new Mock<IClassAccess>();
        classAccess.Setup(x => x.IsMemberOfClassAsync(10, 5, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var service = CreateService(db, classAccess);

        await Assert.ThrowsAsync<ConflictException>(() =>
            service.SubmitAsync(1, 5, new SubmitAssignmentRequest("Lần 2", null)));
    }

    [Fact]
    public async Task SubmitAsync_MaxAttemptsReached_ShouldThrowConflictException()
    {
        await using var db = CreateInMemoryDb();
        db.Assignments.Add(new Assignment
        {
            Id = 1,
            ClassRoomId = 10,
            CreatedById = 2,
            Title = "BT Tối đa 2 lần",
            Deadline = DateTime.UtcNow.AddDays(1),
            AllowResubmit = true,
            MaxAttempts = 2
        });
        db.Submissions.AddRange(
            new Submission { AssignmentId = 1, StudentId = 5, AttemptNumber = 1 },
            new Submission { AssignmentId = 1, StudentId = 5, AttemptNumber = 2 });
        await db.SaveChangesAsync();

        var classAccess = new Mock<IClassAccess>();
        classAccess.Setup(x => x.IsMemberOfClassAsync(10, 5, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var service = CreateService(db, classAccess);

        await Assert.ThrowsAsync<ConflictException>(() =>
            service.SubmitAsync(1, 5, new SubmitAssignmentRequest("Lần 3", null)));
    }

    [Fact]
    public async Task SubmitAsync_ValidRequest_ShouldIncrementAttemptAndPublishEvent()
    {
        await using var db = CreateInMemoryDb();
        db.Assignments.Add(new Assignment
        {
            Id = 1,
            ClassRoomId = 10,
            CreatedById = 2,
            Title = "BT Hợp lệ",
            Deadline = DateTime.UtcNow.AddDays(2),
            AllowResubmit = true,
            MaxAttempts = 3
        });
        db.Submissions.Add(new Submission { AssignmentId = 1, StudentId = 5, AttemptNumber = 1 });
        await db.SaveChangesAsync();

        var classAccess = new Mock<IClassAccess>();
        classAccess.Setup(x => x.IsMemberOfClassAsync(10, 5, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var eventBus = new Mock<IEventBus>();
        var service = CreateService(db, classAccess, eventBus);

        var submission = await service.SubmitAsync(1, 5, new SubmitAssignmentRequest("Bài làm lần 2", "20261204/file.pdf"));

        Assert.Equal(2, submission.AttemptNumber);
        eventBus.Verify(
            b => b.PublishAsync(
                It.Is<SubmissionSubmittedEvent>(e => e.AssignmentId == 1 && e.StudentId == 5 && e.AttemptNumber == 2),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(100.5)]
    public async Task GradeAsync_InvalidScore_ShouldThrowBadRequestException(decimal invalidScore)
    {
        await using var db = CreateInMemoryDb();
        var assign = new Assignment { Id = 1, ClassRoomId = 10, CreatedById = 2, Title = "BT" };
        db.Assignments.Add(assign);
        db.Submissions.Add(new Submission { Id = 7, AssignmentId = 1, StudentId = 5, AttemptNumber = 1 });
        await db.SaveChangesAsync();

        var classAccess = new Mock<IClassAccess>();
        classAccess.Setup(x => x.IsLecturerOfClassAsync(10, 2, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var service = CreateService(db, classAccess);

        await Assert.ThrowsAsync<BadRequestException>(() =>
            service.GradeAsync(7, 2, false, new GradeAssignmentRequest(invalidScore, "Test")));
    }

    [Fact]
    public async Task GradeAsync_DifferentLecturer_ShouldThrowForbiddenException()
    {
        await using var db = CreateInMemoryDb();
        var assign = new Assignment { Id = 1, ClassRoomId = 10, CreatedById = 2, Title = "BT" };
        db.Assignments.Add(assign);
        db.Submissions.Add(new Submission { Id = 7, AssignmentId = 1, StudentId = 5, AttemptNumber = 1 });
        await db.SaveChangesAsync();

        var classAccess = new Mock<IClassAccess>();
        classAccess.Setup(x => x.IsLecturerOfClassAsync(10, 99, It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var service = CreateService(db, classAccess);

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.GradeAsync(7, 99, false, new GradeAssignmentRequest(85, "Không phải lớp của bạn")));
    }

    [Fact]
    public async Task GradeAsync_ClassLecturer_ShouldSaveScoreAndPublishEvent()
    {
        await using var db = CreateInMemoryDb();
        var assign = new Assignment { Id = 1, ClassRoomId = 10, CreatedById = 2, Title = "BT" };
        db.Assignments.Add(assign);
        db.Submissions.Add(new Submission { Id = 7, AssignmentId = 1, StudentId = 5, AttemptNumber = 1 });
        await db.SaveChangesAsync();

        var classAccess = new Mock<IClassAccess>();
        classAccess.Setup(x => x.IsLecturerOfClassAsync(10, 2, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var eventBus = new Mock<IEventBus>();
        var service = CreateService(db, classAccess, eventBus);

        var graded = await service.GradeAsync(7, 2, false, new GradeAssignmentRequest(90, "Tốt"));

        Assert.Equal(90, graded.Score);
        Assert.Equal(2, graded.GraderId);
        Assert.NotNull(graded.GradedAt);

        eventBus.Verify(
            b => b.PublishAsync(
                It.Is<SubmissionGradedEvent>(e => e.SubmissionId == 7 && e.Score == 90 && e.StudentId == 5),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }
}

