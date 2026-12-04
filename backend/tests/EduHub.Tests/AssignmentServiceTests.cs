using EduHub.Assignments.Application.DTOs;
using EduHub.Assignments.Application.Services;
using EduHub.Assignments.Domain;
using EduHub.Assignments.Infrastructure;
using EduHub.Shared.Exceptions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace EduHub.Tests;

public sealed class AssignmentServiceTests : IAsyncDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly AssignmentsDbContext _db;
    private readonly StubClassAccess _classAccess = new(isLecturer: false, isMember: true, canAccess: true);
    private readonly AssignmentService _service;

    public AssignmentServiceTests()
    {
        _connection.Open();
        var options = new DbContextOptionsBuilder<AssignmentsDbContext>()
            .UseSqlite(_connection)
            .Options;
        _db = new AssignmentsDbContext(options);
        _db.Database.EnsureCreated();
        _service = new AssignmentService(
            _db,
            _classAccess,
            new StubUserDirectory(),
            new StubStorage(),
            new StubEventBus());
    }

    [Fact]
    public async Task Submit_enforces_deadline_attempt_limit_and_resubmit_rule()
    {
        var expired = new Assignment
        {
            Id = 1,
            ClassRoomId = 5,
            CreatedById = 10,
            Title = "Expired",
            Deadline = DateTime.UtcNow.AddMinutes(-1),
            AllowResubmit = true,
            MaxAttempts = 2
        };
        _db.Assignments.Add(expired);
        await _db.SaveChangesAsync();

        await Assert.ThrowsAsync<BadRequestException>(
            () => _service.SubmitAsync(expired.Id, 20, new SubmitAssignmentRequest("Nop", null)));

        var limited = new Assignment
        {
            Id = 2,
            ClassRoomId = 5,
            CreatedById = 10,
            Title = "Limited",
            Deadline = DateTime.UtcNow.AddHours(1),
            AllowResubmit = false,
            MaxAttempts = 1
        };
        _db.Assignments.Add(limited);
        await _db.SaveChangesAsync();

        await _service.SubmitAsync(limited.Id, 20, new SubmitAssignmentRequest("Lan 1", null));

        var conflict = await Assert.ThrowsAsync<ConflictException>(
            () => _service.SubmitAsync(limited.Id, 20, new SubmitAssignmentRequest("Lan 2", null)));
        Assert.Equal(409, conflict.StatusCode);
    }

    [Fact]
    public async Task Grade_accepts_only_scores_between_zero_and_one_hundred()
    {
        var assignment = new Assignment
        {
            Id = 1,
            ClassRoomId = 5,
            CreatedById = 10,
            Title = "Assignment",
            Deadline = DateTime.UtcNow.AddHours(1)
        };
        var submission = new Submission
        {
            Id = 1,
            Assignment = assignment,
            StudentId = 20,
            AttemptNumber = 1
        };
        _db.Assignments.Add(assignment);
        _db.Submissions.Add(submission);
        await _db.SaveChangesAsync();
        _classAccess.IsLecturer = true;

        await Assert.ThrowsAsync<BadRequestException>(
            () => _service.GradeAsync(submission.Id, 10, false, new GradeAssignmentRequest(-1, "Invalid")));
        await Assert.ThrowsAsync<BadRequestException>(
            () => _service.GradeAsync(submission.Id, 10, false, new GradeAssignmentRequest(101, "Invalid")));

        var low = await _service.GradeAsync(submission.Id, 10, false, new GradeAssignmentRequest(0, "Zero"));
        Assert.Equal(0, low.Score);
        var graded = await _service.GradeAsync(submission.Id, 10, false, new GradeAssignmentRequest(100, "Perfect"));
        Assert.Equal(100, graded.Score);
        Assert.Equal(10, graded.GraderId);
        Assert.NotNull(graded.GradedAt);
    }

    [Fact]
    public async Task Submit_rejects_closed_assignment_and_records_ungraded_attempt()
    {
        var closed = new Assignment
        {
            Id = 1,
            ClassRoomId = 5,
            CreatedById = 10,
            Title = "Closed",
            Deadline = DateTime.UtcNow.AddHours(2),
            AllowResubmit = true,
            MaxAttempts = 2,
            Status = "Closed"
        };
        _db.Assignments.Add(closed);
        await _db.SaveChangesAsync();

        var statusError = await Assert.ThrowsAsync<BadRequestException>(
            () => _service.SubmitAsync(closed.Id, 20, new SubmitAssignmentRequest("Muon nop", null)));
        Assert.Equal(400, statusError.StatusCode);

        var open = new Assignment
        {
            Id = 2,
            ClassRoomId = 5,
            CreatedById = 10,
            Title = "Open",
            Deadline = DateTime.UtcNow.AddHours(2),
            AllowResubmit = true,
            MaxAttempts = 2,
            Status = "Published"
        };
        _db.Assignments.Add(open);
        await _db.SaveChangesAsync();

        var first = await _service.SubmitAsync(open.Id, 20, new SubmitAssignmentRequest("Lan 1", null));
        var second = await _service.SubmitAsync(open.Id, 20, new SubmitAssignmentRequest("Lan 2", null));
        Assert.Equal(1, first.AttemptNumber);
        Assert.Null(first.Score);
        Assert.Null(first.GradedAt);
        Assert.Equal(2, second.AttemptNumber);

        var limit = await Assert.ThrowsAsync<ConflictException>(
            () => _service.SubmitAsync(open.Id, 20, new SubmitAssignmentRequest("Lan 3", null)));
        Assert.Equal(409, limit.StatusCode);
    }

    [Fact]
    public async Task Grade_rejects_user_who_is_not_the_class_lecturer()
    {
        var assignment = new Assignment
        {
            Id = 1,
            ClassRoomId = 5,
            CreatedById = 10,
            Title = "Assignment",
            Deadline = DateTime.UtcNow.AddHours(1)
        };
        var submission = new Submission
        {
            Id = 1,
            Assignment = assignment,
            StudentId = 20,
            AttemptNumber = 1
        };
        _db.Assignments.Add(assignment);
        _db.Submissions.Add(submission);
        await _db.SaveChangesAsync();
        _classAccess.IsLecturer = false;

        var exception = await Assert.ThrowsAsync<ForbiddenException>(
            () => _service.GradeAsync(submission.Id, 99, false, new GradeAssignmentRequest(80, "No")));
        Assert.Equal(403, exception.StatusCode);
    }

    public async ValueTask DisposeAsync()
    {
        await _db.DisposeAsync();
        await _connection.DisposeAsync();
    }

    private sealed class StubStorage : EduHub.Contracts.IStorageService
    {
        public Task<EduHub.Contracts.PresignedUploadResponse> GeneratePresignedUploadUrlAsync(string originalFileName, string contentType, long sizeBytes) =>
            Task.FromResult(new EduHub.Contracts.PresignedUploadResponse("test/key", "https://example.test/upload", "PUT", DateTime.UtcNow.AddMinutes(15)));
        public Task<string> GeneratePresignedDownloadUrlAsync(string fileKey, string originalFileName, int expiryMinutes = 60, bool inline = false) =>
            Task.FromResult("https://example.test/download");
        public Task UploadStreamAsync(Stream stream, string fileKey, string contentType, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<bool> ExistsAsync(string fileKey, CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task DeleteFileAsync(string fileKey) => Task.CompletedTask;
    }
}
