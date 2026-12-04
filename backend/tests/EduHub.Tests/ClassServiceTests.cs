using EduHub.Academics.Application.DTOs;
using EduHub.Academics.Application.Services;
using EduHub.Academics.Infrastructure;
using EduHub.Shared.Exceptions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace EduHub.Tests;

public sealed class ClassServiceTests : IAsyncDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly AcademicsDbContext _db;
    private readonly StubEventBus _eventBus = new();
    private readonly ClassService _service;

    public ClassServiceTests()
    {
        _connection.Open();
        var options = new DbContextOptionsBuilder<AcademicsDbContext>()
            .UseSqlite(_connection)
            .Options;
        _db = new AcademicsDbContext(options);
        _db.Database.EnsureCreated();
        _service = new ClassService(_db, new StubUserDirectory(), _eventBus);
    }

    [Fact]
    public async Task Create_generates_unique_uppercase_join_code_of_eight_characters()
    {
        _db.Departments.Add(new() { Id = 1, Name = "CNTT", Code = "CNTT" });
        await _db.SaveChangesAsync();

        var first = await _service.CreateAsync(10, new CreateClassRequest("Lop A", null, 1));
        var second = await _service.CreateAsync(10, new CreateClassRequest("Lop B", null, 1));

        Assert.Matches("^[A-Z0-9]{8}$", first.JoinCode);
        Assert.Matches("^[A-Z0-9]{8}$", second.JoinCode);
        Assert.NotEqual(first.JoinCode, second.JoinCode);
        Assert.Equal(8, first.JoinCode.Length);
    }

    [Fact]
    public async Task Create_join_codes_stay_unique_across_many_classes()
    {
        _db.Departments.Add(new() { Id = 1, Name = "CNTT", Code = "CNTT" });
        await _db.SaveChangesAsync();

        var codes = new List<string>();
        for (var i = 0; i < 25; i++)
        {
            var created = await _service.CreateAsync(10, new CreateClassRequest($"Lop {i}", null, 1));
            codes.Add(created.JoinCode);
        }

        Assert.Equal(25, codes.Distinct().Count());
        Assert.All(codes, code => Assert.Matches("^[A-Z0-9]{8}$", code));
    }

    [Fact]
    public async Task Join_rejects_duplicate_active_membership()
    {
        _db.Departments.Add(new() { Id = 1, Name = "CNTT", Code = "CNTT" });
        _db.Classes.Add(new()
        {
            Id = 1,
            Name = "Lop A",
            DepartmentId = 1,
            LecturerId = 10,
            JoinCode = "ABCD1234",
            Status = "Active"
        });
        await _db.SaveChangesAsync();

        var joined = await _service.JoinAsync(20, new JoinClassRequest("abcd1234"));
        var member = await _db.ClassMembers.SingleAsync(x => x.StudentId == 20);
        Assert.Equal(1, joined.Id);
        Assert.Equal("Active", member.Status);

        var exception = await Assert.ThrowsAsync<ConflictException>(
            () => _service.JoinAsync(20, new JoinClassRequest("ABCD1234")));
        Assert.Equal(409, exception.StatusCode);
    }

    [Fact]
    public async Task Join_rejects_archived_class()
    {
        _db.Departments.Add(new() { Id = 1, Name = "CNTT", Code = "CNTT" });
        _db.Classes.Add(new()
        {
            Id = 1,
            Name = "Lop A",
            DepartmentId = 1,
            LecturerId = 10,
            JoinCode = "OLDCLASS",
            Status = "Archived"
        });
        await _db.SaveChangesAsync();

        var exception = await Assert.ThrowsAsync<NotFoundException>(
            () => _service.JoinAsync(20, new JoinClassRequest("oldclass")));
        Assert.Equal(404, exception.StatusCode);
    }

    public async ValueTask DisposeAsync()
    {
        await _db.DisposeAsync();
        await _connection.DisposeAsync();
    }
}
