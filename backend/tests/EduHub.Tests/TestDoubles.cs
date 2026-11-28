using EduHub.Contracts;

namespace EduHub.Tests;

internal sealed class StubUserDirectory : IUserDirectory
{
    public Task<UserSummaryDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
        Task.FromResult<UserSummaryDto?>(new UserSummaryDto(id, $"User {id}", $"user{id}@eduhub.local", "Student", "Active"));

    public Task<Dictionary<int, UserSummaryDto>> GetByIdsAsync(IEnumerable<int> ids, CancellationToken cancellationToken = default) =>
        Task.FromResult(ids.ToDictionary(
            id => id,
            id => new UserSummaryDto(id, $"User {id}", $"user{id}@eduhub.local", "Student", "Active")));
}

internal sealed class StubClassAccess(
    bool isLecturer = false,
    bool isMember = false,
    bool canAccess = false) : IClassAccess
{
    public bool IsLecturer { get; set; } = isLecturer;
    public bool IsMember { get; set; } = isMember;
    public bool CanAccess { get; set; } = canAccess;

    public Task<bool> IsLecturerOfClassAsync(int classId, int userId, CancellationToken cancellationToken = default) =>
        Task.FromResult(IsLecturer);

    public Task<bool> IsMemberOfClassAsync(int classId, int userId, CancellationToken cancellationToken = default) =>
        Task.FromResult(IsMember);

    public Task<bool> CanAccessClassAsync(int classId, int userId, bool isAdmin = false, CancellationToken cancellationToken = default) =>
        Task.FromResult(CanAccess || isAdmin);

    public Task<ClassSummaryDto?> GetClassSummaryAsync(int classId, CancellationToken cancellationToken = default) =>
        Task.FromResult<ClassSummaryDto?>(new ClassSummaryDto(classId, "Test class", null, 1, "Test department", 10, "Active"));
}

internal sealed class StubEventBus : EduHub.Shared.Events.IEventBus
{
    public List<object> Events { get; } = [];

    public Task PublishAsync<TEvent>(TEvent @event, CancellationToken cancellationToken = default)
    {
        Events.Add(@event!);
        return Task.CompletedTask;
    }
}
